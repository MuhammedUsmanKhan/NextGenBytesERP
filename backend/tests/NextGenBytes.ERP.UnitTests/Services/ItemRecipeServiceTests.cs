using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using NextGenBytes.ERP.Application.Common.Interfaces;
using NextGenBytes.ERP.Application.Production.DTOs;
using NextGenBytes.ERP.Domain.Definitions;
using NextGenBytes.ERP.Domain.Products;
using NextGenBytes.ERP.Infrastructure.Persistence;
using NextGenBytes.ERP.Infrastructure.Production.Services;

namespace NextGenBytes.ERP.UnitTests.Services;

public sealed class ItemRecipeServiceTests
{
    private readonly AppDbContext _context;
    private readonly Mock<ISequenceService> _sequenceServiceMock;
    private readonly ItemRecipeService _sut;
    private long _sequenceCounter;

    public ItemRecipeServiceTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new AppDbContext(options);
        _sequenceServiceMock = new Mock<ISequenceService>();
        _sequenceServiceMock
            .Setup(s => s.GetNextSequenceAsync("ItemRecipe", "DEFAULT", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++_sequenceCounter);
        _sut = new ItemRecipeService(_context, _sequenceServiceMock.Object);
    }

    private sealed record SeedData(
        ProductType FinType,
        ProductType SemiType,
        ProductType RawType,
        ProductType PackType,
        Product FinProduct,
        Product OtherFinProduct,
        Product SemiProduct,
        Product OtherSemiProduct,
        Product RawProduct,
        Product PackProduct,
        Product InactiveRawProduct);

    private async Task<SeedData> SeedBaseAsync()
    {
        var finType = new ProductType { Id = Guid.NewGuid(), Code = "FIN", Name = "Finished Goods", CodePrefix = 2000000, Status = "Active", CreatedBy = "test" };
        var semiType = new ProductType { Id = Guid.NewGuid(), Code = "SEMI", Name = "Semi Finished", CodePrefix = 3000000, Status = "Active", CreatedBy = "test" };
        var rawType = new ProductType { Id = Guid.NewGuid(), Code = "RAW", Name = "Raw Material", CodePrefix = 1000000, Status = "Active", CreatedBy = "test" };
        var packType = new ProductType { Id = Guid.NewGuid(), Code = "PACK", Name = "Packing Material", CodePrefix = 4000000, Status = "Active", CreatedBy = "test" };

        var cat = new MainCategory { Id = Guid.NewGuid(), Code = "CAT-000001", Name = "General", Status = "Active", CreatedBy = "test" };
        var unit = new Unit { Id = Guid.NewGuid(), Code = "UNIT-000001", Name = "Kilogram", ShortName = "KG", Status = "Active", CreatedBy = "test" };

        // Deliberately cross ProductCode prefixes (FIN with 1000001, RAW with 2000002) to verify ProductType field is used, not code prefix
        var finProduct = new Product { Id = Guid.NewGuid(), ProductCode = "1000001", Name = "Finished Shirt", ProductTypeId = finType.Id, CategoryId = cat.Id, UnitId = unit.Id, Status = "Active", CreatedBy = "test" };
        var otherFinProduct = new Product { Id = Guid.NewGuid(), ProductCode = "2000001", Name = "Finished Jacket", ProductTypeId = finType.Id, CategoryId = cat.Id, UnitId = unit.Id, Status = "Active", CreatedBy = "test" };
        var semiProduct = new Product { Id = Guid.NewGuid(), ProductCode = "3000001", Name = "Dyed Fabric", ProductTypeId = semiType.Id, CategoryId = cat.Id, UnitId = unit.Id, Status = "Active", CreatedBy = "test" };
        var otherSemiProduct = new Product { Id = Guid.NewGuid(), ProductCode = "3000002", Name = "Cut Panels", ProductTypeId = semiType.Id, CategoryId = cat.Id, UnitId = unit.Id, Status = "Active", CreatedBy = "test" };
        var rawProduct = new Product { Id = Guid.NewGuid(), ProductCode = "2000002", Name = "Cotton Yarn", ProductTypeId = rawType.Id, CategoryId = cat.Id, UnitId = unit.Id, Status = "Active", CreatedBy = "test" };
        var packProduct = new Product { Id = Guid.NewGuid(), ProductCode = "4000001", Name = "Poly Bag", ProductTypeId = packType.Id, CategoryId = cat.Id, UnitId = unit.Id, Status = "Active", CreatedBy = "test" };
        var inactiveRawProduct = new Product { Id = Guid.NewGuid(), ProductCode = "1000009", Name = "Old Dye", ProductTypeId = rawType.Id, CategoryId = cat.Id, UnitId = unit.Id, Status = "Inactive", CreatedBy = "test" };

        _context.ProductTypes.AddRange(finType, semiType, rawType, packType);
        _context.MainCategories.Add(cat);
        _context.Units.Add(unit);
        _context.Products.AddRange(finProduct, otherFinProduct, semiProduct, otherSemiProduct, rawProduct, packProduct, inactiveRawProduct);
        await _context.SaveChangesAsync();

        return new SeedData(finType, semiType, rawType, packType, finProduct, otherFinProduct, semiProduct, otherSemiProduct, rawProduct, packProduct, inactiveRawProduct);
    }

    [Fact]
    public async Task CreateAsync_FinishedGoodsRecipe_AllowsSemiRawAndPacking_AndPreservesDecimal8Precision()
    {
        var seed = await SeedBaseAsync();

        var result = await _sut.CreateAsync(new CreateItemRecipeRequest(
            ProductId: seed.FinProduct.Id,
            Status: "Active",
            Items:
            [
                new(seed.SemiProduct.Id, "Body panels", "2.50000005", "1.50"),
                new(seed.RawProduct.Id, "Thread", "0.00012500", "0"),
                new(seed.PackProduct.Id, "Outer bag", "1", "0"),
            ]), "creator");

        result.Success.Should().BeTrue();
        result.Data!.RecipeCode.Should().Be("RCP-000001");
        result.Data.Items.Should().HaveCount(3);
        result.Data.Items[0].Quantity.Should().Be("2.50000005");
        result.Data.Items[1].Quantity.Should().Be("0.000125");
    }

    [Fact]
    public async Task CreateAndGetByIdAsync_Preserves15DecimalPrecisionExactly()
    {
        var seed = await SeedBaseAsync();
        const string qty15 = "1234.123456789012345";
        const string wastage15 = "250.123456789012345";

        var created = await _sut.CreateAsync(new CreateItemRecipeRequest(
            ProductId: seed.FinProduct.Id,
            Status: "Active",
            Items:
            [
                new(seed.RawProduct.Id, "High precision yarn", qty15, wastage15),
            ]), "creator");

        created.Success.Should().BeTrue();
        created.Data!.Items.Should().ContainSingle();
        created.Data.Items[0].Quantity.Should().Be(qty15);
        created.Data.Items[0].Wastage.Should().Be(wastage15);

        _context.ChangeTracker.Clear();

        var reloaded = await _sut.GetByIdAsync(created.Data.Id);
        reloaded.Success.Should().BeTrue();
        reloaded.Data!.Items.Should().ContainSingle();
        reloaded.Data.Items[0].Quantity.Should().Be(qty15);
        reloaded.Data.Items[0].Wastage.Should().Be(wastage15);
    }

    [Fact]
    public async Task CreateAsync_FinishedGoodsRecipe_RejectsFinishedGoodsComponent()
    {
        var seed = await SeedBaseAsync();

        var result = await _sut.CreateAsync(new CreateItemRecipeRequest(
            ProductId: seed.FinProduct.Id,
            Status: "Draft",
            Items: [new(seed.OtherFinProduct.Id, null, "1", "0")]), "creator");

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Finished Goods recipes may only contain Semi Finished, Raw Material, or Packing Material");
    }

    [Fact]
    public async Task CreateAsync_SemiFinishedRecipe_RejectsSemiFinishedAndFinishedComponents()
    {
        var seed = await SeedBaseAsync();

        var semiResult = await _sut.CreateAsync(new CreateItemRecipeRequest(
            ProductId: seed.SemiProduct.Id,
            Status: "Draft",
            Items: [new(seed.OtherSemiProduct.Id, null, "1", "0")]), "creator");

        semiResult.Success.Should().BeFalse();
        semiResult.Message.Should().Contain("Semi Finished recipes may only contain Raw Material or Packing Material");

        var validResult = await _sut.CreateAsync(new CreateItemRecipeRequest(
            ProductId: seed.SemiProduct.Id,
            Status: "Active",
            Items:
            [
                new(seed.RawProduct.Id, null, "3.25", "2"),
                new(seed.PackProduct.Id, null, "1", "0"),
            ]), "creator");

        validResult.Success.Should().BeTrue();
    }

    [Fact]
    public async Task CreateAsync_EnforcesOneActiveRecipePerProduct_WhileAllowingMultipleDrafts()
    {
        var seed = await SeedBaseAsync();

        var firstActive = await _sut.CreateAsync(new CreateItemRecipeRequest(
            seed.FinProduct.Id, "Active", [new(seed.RawProduct.Id, null, "1", "0")]), "creator");
        firstActive.Success.Should().BeTrue();

        var secondActive = await _sut.CreateAsync(new CreateItemRecipeRequest(
            seed.FinProduct.Id, "Active", [new(seed.RawProduct.Id, null, "2", "0")]), "creator");
        secondActive.Success.Should().BeFalse();
        secondActive.Message.Should().Contain("Active recipe already exists");

        var draft = await _sut.CreateAsync(new CreateItemRecipeRequest(
            seed.FinProduct.Id, "Draft", [new(seed.RawProduct.Id, null, "2", "0")]), "creator");
        draft.Success.Should().BeTrue();
        draft.Data!.RecipeCode.Should().Be("RCP-000002");
    }

    [Fact]
    public async Task CreateAsync_RejectsDuplicatesInvalidQuantitiesWastageAndInactiveItems()
    {
        var seed = await SeedBaseAsync();

        var duplicateRes = await _sut.CreateAsync(new CreateItemRecipeRequest(
            seed.FinProduct.Id, "Draft",
            [new(seed.RawProduct.Id, null, "1", "0"), new(seed.RawProduct.Id, null, "2", "0")]), "creator");
        duplicateRes.Success.Should().BeFalse();
        duplicateRes.Message.Should().Contain("Duplicate items");

        var zeroQtyRes = await _sut.CreateAsync(new CreateItemRecipeRequest(
            seed.FinProduct.Id, "Draft",
            [new(seed.RawProduct.Id, null, "0", "0")]), "creator");
        zeroQtyRes.Success.Should().BeFalse();

        var tooManyDecimalsRes = await _sut.CreateAsync(new CreateItemRecipeRequest(
            seed.FinProduct.Id, "Draft",
            [new(seed.RawProduct.Id, null, "1.1234567890123456", "0")]), "creator");
        tooManyDecimalsRes.Success.Should().BeFalse();
        tooManyDecimalsRes.Message.Should().Contain("15 decimal places");

        var badWastageRes = await _sut.CreateAsync(new CreateItemRecipeRequest(
            seed.FinProduct.Id, "Draft",
            [new(seed.RawProduct.Id, null, "1", "-1")]), "creator");
        badWastageRes.Success.Should().BeFalse();

        var inactiveItemRes = await _sut.CreateAsync(new CreateItemRecipeRequest(
            seed.FinProduct.Id, "Draft",
            [new(seed.InactiveRawProduct.Id, null, "1", "0")]), "creator");
        inactiveItemRes.Success.Should().BeFalse();
        inactiveItemRes.Message.Should().Contain("Active");
    }

    [Fact]
    public async Task DeleteAsync_SoftDeletesAndNeverReusesRecipeCode()
    {
        var seed = await SeedBaseAsync();

        var created1 = await _sut.CreateAsync(new CreateItemRecipeRequest(
            seed.FinProduct.Id, "Active", [new(seed.RawProduct.Id, null, "1", "0")]), "creator");
        created1.Data!.RecipeCode.Should().Be("RCP-000001");

        var deleted = await _sut.DeleteAsync(created1.Data.Id, "deleter");
        deleted.Success.Should().BeTrue();

        var fetchDeleted = await _sut.GetByIdAsync(created1.Data.Id);
        fetchDeleted.Success.Should().BeFalse();

        // Active slot is freed after soft delete, and next sequence number is RCP-000002 (never reused)
        var created2 = await _sut.CreateAsync(new CreateItemRecipeRequest(
            seed.FinProduct.Id, "Active", [new(seed.PackProduct.Id, null, "2", "0")]), "creator");
        created2.Success.Should().BeTrue();
        created2.Data!.RecipeCode.Should().Be("RCP-000002");
    }

    [Fact]
    public async Task UpdateAsync_PreservesRecipeCodeAndUpdatesItems()
    {
        var seed = await SeedBaseAsync();

        var created = await _sut.CreateAsync(new CreateItemRecipeRequest(
            seed.FinProduct.Id, "Draft", [new(seed.RawProduct.Id, "Yarn", "1", "0")]), "creator");

        var updated = await _sut.UpdateAsync(created.Data!.Id, new UpdateItemRecipeRequest(
            seed.FinProduct.Id, "Active",
            [new(seed.PackProduct.Id, "Bag", "4", "5")]), "updater");

        updated.Success.Should().BeTrue();
        updated.Data!.RecipeCode.Should().Be("RCP-000001");
        updated.Data.Status.Should().Be("Active");
        updated.Data.Items.Should().ContainSingle().Which.ItemId.Should().Be(seed.PackProduct.Id);
    }
}
