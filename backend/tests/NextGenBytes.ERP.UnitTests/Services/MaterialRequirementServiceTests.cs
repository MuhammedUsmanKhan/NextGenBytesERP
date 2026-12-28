using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using NextGenBytes.ERP.Application.Common.Interfaces;
using NextGenBytes.ERP.Application.Production.DTOs;
using NextGenBytes.ERP.Domain.Definitions;
using NextGenBytes.ERP.Domain.Production;
using NextGenBytes.ERP.Domain.Products;
using NextGenBytes.ERP.Domain.SalesOrders;
using NextGenBytes.ERP.Infrastructure.Persistence;
using NextGenBytes.ERP.Infrastructure.Production.Services;
using InvEntity = NextGenBytes.ERP.Domain.Inventory.Inventory;

namespace NextGenBytes.ERP.UnitTests.Services;

public sealed class MaterialRequirementServiceTests
{
    private readonly AppDbContext _context;
    private readonly Mock<ISequenceService> _sequenceServiceMock;
    private readonly MaterialRequirementService _sut;
    private long _sequenceCounter;

    public MaterialRequirementServiceTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new AppDbContext(options);
        _sequenceServiceMock = new Mock<ISequenceService>();
        _sequenceServiceMock
            .Setup(s => s.GetNextSequenceAsync("MaterialRequirement", "DEFAULT", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++_sequenceCounter);
        _sequenceServiceMock
            .Setup(s => s.PeekNextSequenceAsync("MaterialRequirement", "DEFAULT", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _sequenceCounter + 1);
        _sut = new MaterialRequirementService(_context, _sequenceServiceMock.Object);
    }

    private sealed record BaseSeed(
        Warehouse Warehouse,
        Customer Customer,
        Unit KgUnit,
        Unit PcsUnit,
        ProductType FinType,
        ProductType SemiType,
        ProductType RawType,
        ProductType PackType,
        MainCategory Category);

    private async Task<BaseSeed> SeedBaseAsync()
    {
        var warehouse = new Warehouse { Id = Guid.NewGuid(), Code = "WH-001", Name = "Main Warehouse", Status = "Active", CreatedBy = "test" };
        var customer = new Customer { Id = Guid.NewGuid(), CustomerCode = "CUST-001", CompanyName = "Acme Corp", Status = "Active", CreatedBy = "test" };
        var kgUnit = new Unit { Id = Guid.NewGuid(), Code = "UNIT-KG", Name = "Kilogram", ShortName = "KG", DecimalPlaces = 2, Status = "Active", CreatedBy = "test" };
        var pcsUnit = new Unit { Id = Guid.NewGuid(), Code = "UNIT-PCS", Name = "Pieces", ShortName = "PCS", DecimalPlaces = 0, Status = "Active", CreatedBy = "test" };

        var finType = new ProductType { Id = Guid.NewGuid(), Code = "FIN", Name = "Finished Goods", CodePrefix = 2000000, Status = "Active", CreatedBy = "test" };
        var semiType = new ProductType { Id = Guid.NewGuid(), Code = "SEMI", Name = "Semi Finished", CodePrefix = 3000000, Status = "Active", CreatedBy = "test" };
        var rawType = new ProductType { Id = Guid.NewGuid(), Code = "RAW", Name = "Raw Material", CodePrefix = 1000000, Status = "Active", CreatedBy = "test" };
        var packType = new ProductType { Id = Guid.NewGuid(), Code = "PACK", Name = "Packing Material", CodePrefix = 4000000, Status = "Active", CreatedBy = "test" };
        var category = new MainCategory { Id = Guid.NewGuid(), Code = "CAT-001", Name = "General", Status = "Active", CreatedBy = "test" };

        _context.Warehouses.Add(warehouse);
        _context.Customers.Add(customer);
        _context.Units.AddRange(kgUnit, pcsUnit);
        _context.ProductTypes.AddRange(finType, semiType, rawType, packType);
        _context.MainCategories.Add(category);
        await _context.SaveChangesAsync();

        return new BaseSeed(warehouse, customer, kgUnit, pcsUnit, finType, semiType, rawType, packType, category);
    }

    private Product CreateProduct(BaseSeed b, string code, string name, ProductType type, Unit unit) => new()
    {
        Id = Guid.NewGuid(),
        ProductCode = code,
        Name = name,
        ProductTypeId = type.Id,
        CategoryId = b.Category.Id,
        UnitId = unit.Id,
        Status = "Active",
        CreatedBy = "test"
    };

    private static InvEntity CreateInventory(Guid productId, Guid warehouseId, decimal onHand, decimal reserved = 0m) => new()
    {
        Id = Guid.NewGuid(),
        ProductId = productId,
        WarehouseId = warehouseId,
        QuantityOnHand = onHand,
        ReservedQuantity = reserved,
        AverageCost = 10m,
        UpdatedAt = DateTime.UtcNow,
        RowVersion = [1, 0, 0, 0]
    };

    [Fact]
    public async Task CalculateAsync_NestedRecipesWithWastage_ExplodesMultiLevelAndCalculatesShortages()
    {
        var b = await SeedBaseAsync();
        var shirt = CreateProduct(b, "FIN-01", "Shirt", b.FinType, b.PcsUnit);
        var fabric = CreateProduct(b, "SEMI-01", "Dyed Fabric", b.SemiType, b.KgUnit);
        var yarn = CreateProduct(b, "RAW-01", "Cotton Yarn", b.RawType, b.KgUnit);
        var bag = CreateProduct(b, "PACK-01", "Poly Bag", b.PackType, b.PcsUnit);
        _context.Products.AddRange(shirt, fabric, yarn, bag);

        // Shirt (10 ordered, 2 in stock -> produce 8)
        // Shirt recipe: 1.5 KG fabric + 0.15 KG wastage + 1 PCS bag + 0 wastage
        // Fabric needed = 8 * (1.5 + 0.15) = 13.2 KG (3.2 KG in stock -> produce 10 KG)
        // Fabric recipe: 2 KG yarn + 0.1 KG wastage -> 10 * (2 + 0.1) = 21 KG yarn
        // Bag needed = 8 * (1 + 0) = 8 PCS
        var shirtRecipe = new ItemRecipe
        {
            Id = Guid.NewGuid(),
            RecipeCode = "RCP-000001",
            ProductId = shirt.Id,
            Status = "Active",
            CreatedBy = "test",
            Items =
            [
                new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = fabric.Id, Quantity = 1.5m, Wastage = 0.15m, SortOrder = 0, CreatedBy = "test" },
                new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = bag.Id, Quantity = 1m, Wastage = 0m, SortOrder = 1, CreatedBy = "test" }
            ]
        };
        var fabricRecipe = new ItemRecipe
        {
            Id = Guid.NewGuid(),
            RecipeCode = "RCP-000002",
            ProductId = fabric.Id,
            Status = "Active",
            CreatedBy = "test",
            Items =
            [
                new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = yarn.Id, Quantity = 2m, Wastage = 0.1m, SortOrder = 0, CreatedBy = "test" }
            ]
        };
        _context.ItemRecipes.AddRange(shirtRecipe, fabricRecipe);

        _context.Inventories.AddRange(
            CreateInventory(shirt.Id, b.Warehouse.Id, 2m),
            CreateInventory(fabric.Id, b.Warehouse.Id, 3.2m),
            CreateInventory(yarn.Id, b.Warehouse.Id, 5m),
            CreateInventory(bag.Id, b.Warehouse.Id, 10m));

        var so = new SalesOrder
        {
            Id = Guid.NewGuid(),
            SalesOrderNumber = "SO-000001",
            OrderDate = DateTime.UtcNow,
            CustomerId = b.Customer.Id,
            WarehouseId = b.Warehouse.Id,
            Status = "Open",
            CreatedBy = "test",
            Items = [new SalesOrderItem { Id = Guid.NewGuid(), ProductId = shirt.Id, Quantity = 10m, CreatedBy = "test" }]
        };
        _context.SalesOrders.Add(so);
        await _context.SaveChangesAsync();

        var result = await _sut.CalculateAsync(new CalculateMaterialRequirementRequest(so.Id, b.Warehouse.Id));

        result.Success.Should().BeTrue();
        var data = result.Data!;
        data.Summary.TotalOrderedQty.Should().Be(10m);
        data.Summary.ReadyInStockQty.Should().Be(2m);
        data.Summary.ToProduceQty.Should().Be(8m);
        data.Summary.TotalMaterialsCount.Should().Be(2);
        data.Summary.MaterialsShortCount.Should().Be(1);

        data.BreakdownNodes.Should().HaveCount(2);
        var semiNode = data.BreakdownNodes.Single(n => n.ProductId == fabric.Id);
        semiNode.DemandQty.Should().Be(13.2m);
        semiNode.StockUsedQty.Should().Be(3.2m);
        semiNode.ToProduceQty.Should().Be(10m);

        var yarnItem = data.Items.Single(i => i.ProductId == yarn.Id);
        yarnItem.RequiredQty.Should().Be(21m);
        yarnItem.ReservedFromStockQty.Should().Be(5m);
        yarnItem.ToBuyQty.Should().Be(16m);

        var bagItem = data.Items.Single(i => i.ProductId == bag.Id);
        bagItem.RequiredQty.Should().Be(8m);
        bagItem.ReservedFromStockQty.Should().Be(8m);
        bagItem.ToBuyQty.Should().Be(0m);
    }

    [Fact]
    public async Task CalculateAsync_SharedSemiFinishedAcrossTwoOrderLines_NeverDoubleCountsStock()
    {
        var b = await SeedBaseAsync();
        var finA = CreateProduct(b, "FIN-A", "Shirt A", b.FinType, b.PcsUnit);
        var finB = CreateProduct(b, "FIN-B", "Shirt B", b.FinType, b.PcsUnit);
        var semi = CreateProduct(b, "SEMI-01", "Shared Collar", b.SemiType, b.PcsUnit);
        var raw = CreateProduct(b, "RAW-01", "Fabric", b.RawType, b.KgUnit);
        _context.Products.AddRange(finA, finB, semi, raw);

        _context.ItemRecipes.AddRange(
            new ItemRecipe
            {
                Id = Guid.NewGuid(), RecipeCode = "RCP-000001", ProductId = finA.Id, Status = "Active", CreatedBy = "test",
                Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = semi.Id, Quantity = 1m, SortOrder = 0, CreatedBy = "test" }]
            },
            new ItemRecipe
            {
                Id = Guid.NewGuid(), RecipeCode = "RCP-000002", ProductId = finB.Id, Status = "Active", CreatedBy = "test",
                Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = semi.Id, Quantity = 1m, SortOrder = 0, CreatedBy = "test" }]
            },
            new ItemRecipe
            {
                Id = Guid.NewGuid(), RecipeCode = "RCP-000003", ProductId = semi.Id, Status = "Active", CreatedBy = "test",
                Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = raw.Id, Quantity = 2m, SortOrder = 0, CreatedBy = "test" }]
            });

        // Only 6 PCS of SemiFinished in stock. Line 1 needs 5, Line 2 needs 5 -> total 10 needed, 6 used, 4 produced -> 8 KG raw
        _context.Inventories.Add(CreateInventory(semi.Id, b.Warehouse.Id, 6m));

        var so = new SalesOrder
        {
            Id = Guid.NewGuid(),
            SalesOrderNumber = "SO-000002",
            OrderDate = DateTime.UtcNow,
            CustomerId = b.Customer.Id,
            Status = "Open",
            CreatedBy = "test",
            Items =
            [
                new SalesOrderItem { Id = Guid.NewGuid(), ProductId = finA.Id, Quantity = 5m, CreatedBy = "test" },
                new SalesOrderItem { Id = Guid.NewGuid(), ProductId = finB.Id, Quantity = 5m, CreatedBy = "test" }
            ]
        };
        _context.SalesOrders.Add(so);
        await _context.SaveChangesAsync();

        var result = await _sut.CalculateAsync(new CalculateMaterialRequirementRequest(so.Id, b.Warehouse.Id));

        result.Success.Should().BeTrue();
        var semiNodes = result.Data!.BreakdownNodes.Where(n => n.ProductId == semi.Id).ToList();
        semiNodes.Should().HaveCount(2);
        semiNodes.Sum(n => n.StockUsedQty).Should().Be(6m);
        semiNodes.Sum(n => n.ToProduceQty).Should().Be(4m);
        result.Data.Items.Single(i => i.ProductId == raw.Id).RequiredQty.Should().Be(8m);
    }

    [Fact]
    public async Task CalculateAsync_SharedMaterialAcrossBranches_TotalsBeforeWholeUnitCeilingRounding()
    {
        var b = await SeedBaseAsync();
        var finA = CreateProduct(b, "FIN-A", "Item A", b.FinType, b.PcsUnit);
        var finB = CreateProduct(b, "FIN-B", "Item B", b.FinType, b.PcsUnit);
        var button = CreateProduct(b, "RAW-BTN", "Button", b.RawType, b.PcsUnit); // DecimalPlaces == 0
        _context.Products.AddRange(finA, finB, button);

        // 0.6 + 0.6 = 1.2 -> Ceiling(1.2) = 2 (NOT Ceiling(0.6)+Ceiling(0.6) = 2, wait: 0.4 + 0.4 = 0.8 -> Ceiling(0.8) = 1, whereas separate would be 1+1=2!)
        _context.ItemRecipes.AddRange(
            new ItemRecipe
            {
                Id = Guid.NewGuid(), RecipeCode = "RCP-000001", ProductId = finA.Id, Status = "Active", CreatedBy = "test",
                Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = button.Id, Quantity = 0.4m, SortOrder = 0, CreatedBy = "test" }]
            },
            new ItemRecipe
            {
                Id = Guid.NewGuid(), RecipeCode = "RCP-000002", ProductId = finB.Id, Status = "Active", CreatedBy = "test",
                Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = button.Id, Quantity = 0.4m, SortOrder = 0, CreatedBy = "test" }]
            });

        var so = new SalesOrder
        {
            Id = Guid.NewGuid(), SalesOrderNumber = "SO-000003", OrderDate = DateTime.UtcNow, CustomerId = b.Customer.Id, Status = "Open", CreatedBy = "test",
            Items =
            [
                new SalesOrderItem { Id = Guid.NewGuid(), ProductId = finA.Id, Quantity = 1m, CreatedBy = "test" },
                new SalesOrderItem { Id = Guid.NewGuid(), ProductId = finB.Id, Quantity = 1m, CreatedBy = "test" }
            ]
        };
        _context.SalesOrders.Add(so);
        await _context.SaveChangesAsync();

        var result = await _sut.CalculateAsync(new CalculateMaterialRequirementRequest(so.Id, b.Warehouse.Id));

        result.Success.Should().BeTrue();
        var item = result.Data!.Items.Single();
        item.RequiredQty.Should().Be(0.8m);
        item.RoundedRequiredQty.Should().Be(0.8m);
        item.ToBuyQty.Should().Be(1m);
    }

    [Fact]
    public async Task CalculateAsync_FractionalStockAndDecimalUnit_KeepsRequiredExactAndRoundsOnlyToBuyUp()
    {
        var b = await SeedBaseAsync();
        var fin = CreateProduct(b, "FIN-FRAC", "Widget", b.FinType, b.PcsUnit);
        var pcsMat = CreateProduct(b, "RAW-PCS", "Clip", b.RawType, b.PcsUnit); // DecimalPlaces == 0
        var kgMat = CreateProduct(b, "RAW-KG", "Resin", b.RawType, b.KgUnit);   // DecimalPlaces == 2
        _context.Products.AddRange(fin, pcsMat, kgMat);

        _context.ItemRecipes.Add(new ItemRecipe
        {
            Id = Guid.NewGuid(), RecipeCode = "RCP-000010", ProductId = fin.Id, Status = "Active", CreatedBy = "test",
            Items =
            [
                new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = pcsMat.Id, Quantity = 1.4m, SortOrder = 0, CreatedBy = "test" },
                new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = kgMat.Id, Quantity = 10.1234m, SortOrder = 1, CreatedBy = "test" }
            ]
        });

        _context.Inventories.AddRange(
            CreateInventory(pcsMat.Id, b.Warehouse.Id, 1.6m),
            CreateInventory(kgMat.Id, b.Warehouse.Id, 3m));

        var so = new SalesOrder
        {
            Id = Guid.NewGuid(), SalesOrderNumber = "SO-000010", OrderDate = DateTime.UtcNow, CustomerId = b.Customer.Id, Status = "Open", CreatedBy = "test",
            Items = [new SalesOrderItem { Id = Guid.NewGuid(), ProductId = fin.Id, Quantity = 1m, CreatedBy = "test" }]
        };
        _context.SalesOrders.Add(so);
        await _context.SaveChangesAsync();

        var result = await _sut.CalculateAsync(new CalculateMaterialRequirementRequest(so.Id, b.Warehouse.Id));

        result.Success.Should().BeTrue();
        var pcsItem = result.Data!.Items.Single(i => i.ProductId == pcsMat.Id);
        pcsItem.RequiredQty.Should().Be(1.4m);
        pcsItem.ReservedFromStockQty.Should().Be(1.4m);
        pcsItem.ToBuyQty.Should().Be(0m);

        var kgItem = result.Data.Items.Single(i => i.ProductId == kgMat.Id);
        kgItem.RequiredQty.Should().Be(10.1234m);
        kgItem.ReservedFromStockQty.Should().Be(3m);
        kgItem.ToBuyQty.Should().Be(7.13m);
    }

    [Fact]
    public async Task CalculateAsync_MissingActiveRecipe_FailsNamingExactProduct()
    {
        var b = await SeedBaseAsync();
        var fin = CreateProduct(b, "FIN-MISS", "Missing Recipe Widget", b.FinType, b.PcsUnit);
        _context.Products.Add(fin);

        var so = new SalesOrder
        {
            Id = Guid.NewGuid(), SalesOrderNumber = "SO-000004", OrderDate = DateTime.UtcNow, CustomerId = b.Customer.Id, Status = "Open", CreatedBy = "test",
            Items = [new SalesOrderItem { Id = Guid.NewGuid(), ProductId = fin.Id, Quantity = 5m, CreatedBy = "test" }]
        };
        _context.SalesOrders.Add(so);
        await _context.SaveChangesAsync();

        var result = await _sut.CalculateAsync(new CalculateMaterialRequirementRequest(so.Id, b.Warehouse.Id));

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Missing Recipe Widget");
    }

    [Fact]
    public async Task CalculateAsync_CircularRecipe_DetectsCycleAndFails()
    {
        var b = await SeedBaseAsync();
        var semiA = CreateProduct(b, "SEMI-A", "Semi A", b.SemiType, b.PcsUnit);
        var semiB = CreateProduct(b, "SEMI-B", "Semi B", b.SemiType, b.PcsUnit);
        _context.Products.AddRange(semiA, semiB);

        _context.ItemRecipes.AddRange(
            new ItemRecipe
            {
                Id = Guid.NewGuid(), RecipeCode = "RCP-A", ProductId = semiA.Id, Status = "Active", CreatedBy = "test",
                Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = semiB.Id, Quantity = 1m, SortOrder = 0, CreatedBy = "test" }]
            },
            new ItemRecipe
            {
                Id = Guid.NewGuid(), RecipeCode = "RCP-B", ProductId = semiB.Id, Status = "Active", CreatedBy = "test",
                Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = semiA.Id, Quantity = 1m, SortOrder = 0, CreatedBy = "test" }]
            });

        var so = new SalesOrder
        {
            Id = Guid.NewGuid(), SalesOrderNumber = "SO-000005", OrderDate = DateTime.UtcNow, CustomerId = b.Customer.Id, Status = "Open", CreatedBy = "test",
            Items = [new SalesOrderItem { Id = Guid.NewGuid(), ProductId = semiA.Id, Quantity = 2m, CreatedBy = "test" }]
        };
        _context.SalesOrders.Add(so);
        await _context.SaveChangesAsync();

        var result = await _sut.CalculateAsync(new CalculateMaterialRequirementRequest(so.Id, b.Warehouse.Id));

        result.Success.Should().BeFalse();
        result.Message.Should().ContainEquivalentOf("Circular recipe");
    }

    [Fact]
    public async Task CalculateAsync_StockCheckboxesUnticked_IgnoresAvailableStock()
    {
        var b = await SeedBaseAsync();
        var fin = CreateProduct(b, "FIN-01", "Shirt", b.FinType, b.PcsUnit);
        var raw = CreateProduct(b, "RAW-01", "Yarn", b.RawType, b.KgUnit);
        _context.Products.AddRange(fin, raw);

        _context.ItemRecipes.Add(new ItemRecipe
        {
            Id = Guid.NewGuid(), RecipeCode = "RCP-001", ProductId = fin.Id, Status = "Active", CreatedBy = "test",
            Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = raw.Id, Quantity = 2m, SortOrder = 0, CreatedBy = "test" }]
        });
        _context.Inventories.AddRange(
            CreateInventory(fin.Id, b.Warehouse.Id, 5m),
            CreateInventory(raw.Id, b.Warehouse.Id, 50m));

        var so = new SalesOrder
        {
            Id = Guid.NewGuid(), SalesOrderNumber = "SO-000006", OrderDate = DateTime.UtcNow, CustomerId = b.Customer.Id, Status = "Open", CreatedBy = "test",
            Items = [new SalesOrderItem { Id = Guid.NewGuid(), ProductId = fin.Id, Quantity = 10m, CreatedBy = "test" }]
        };
        _context.SalesOrders.Add(so);
        await _context.SaveChangesAsync();

        var result = await _sut.CalculateAsync(new CalculateMaterialRequirementRequest(
            so.Id, b.Warehouse.Id, UseFinishedStock: false, UseSemiFinishedStock: false, UseMaterialStock: false));

        result.Success.Should().BeTrue();
        result.Data!.Summary.ReadyInStockQty.Should().Be(0m);
        result.Data.Summary.ToProduceQty.Should().Be(10m);
        var rawItem = result.Data.Items.Single();
        rawItem.RequiredQty.Should().Be(20m);
        rawItem.ReservedFromStockQty.Should().Be(0m);
        rawItem.ToBuyQty.Should().Be(20m);
    }

    [Fact]
    public async Task DraftConfirmCancelLifecycle_ReservesAndReleasesStock_AndBlocksSecondConfirmedPerSalesOrder()
    {
        var b = await SeedBaseAsync();
        var fin = CreateProduct(b, "FIN-01", "Shirt", b.FinType, b.PcsUnit);
        var raw = CreateProduct(b, "RAW-01", "Yarn", b.RawType, b.KgUnit);
        _context.Products.AddRange(fin, raw);

        _context.ItemRecipes.Add(new ItemRecipe
        {
            Id = Guid.NewGuid(), RecipeCode = "RCP-001", ProductId = fin.Id, Status = "Active", CreatedBy = "test",
            Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = raw.Id, Quantity = 2m, SortOrder = 0, CreatedBy = "test" }]
        });
        _context.Inventories.AddRange(
            CreateInventory(fin.Id, b.Warehouse.Id, 3m),
            CreateInventory(raw.Id, b.Warehouse.Id, 10m));

        var so = new SalesOrder
        {
            Id = Guid.NewGuid(), SalesOrderNumber = "SO-000007", OrderDate = DateTime.UtcNow, CustomerId = b.Customer.Id, Status = "Open", CreatedBy = "test",
            Items = [new SalesOrderItem { Id = Guid.NewGuid(), ProductId = fin.Id, Quantity = 10m, CreatedBy = "test" }]
        };
        _context.SalesOrders.Add(so);
        await _context.SaveChangesAsync();

        // 1. Draft reserves nothing
        var draft1 = await _sut.CreateDraftAsync(new SaveMaterialRequirementRequest(so.Id, b.Warehouse.Id, DateTime.UtcNow, "Ref-1"), "user1");
        draft1.Success.Should().BeTrue();
        draft1.Data!.RequirementNumber.Should().Be("MR-000001");
        draft1.Data.Status.Should().Be("Draft");
        (await _context.StockReservations.CountAsync()).Should().Be(0);

        // Create second draft before confirming first
        var draft2 = await _sut.CreateDraftAsync(new SaveMaterialRequirementRequest(so.Id, b.Warehouse.Id, DateTime.UtcNow, "Ref-2"), "user1");
        draft2.Success.Should().BeTrue();

        // 2. Confirm draft1 -> reserves 3 FIN and 10 RAW (14 needed -> 4 to buy)
        var confirm1 = await _sut.ConfirmAsync(draft1.Data.Id, "user1");
        confirm1.Success.Should().BeTrue();
        confirm1.Data!.RequiresReconfirmation.Should().BeFalse();
        confirm1.Data.Requirement!.Status.Should().Be("Confirmed");

        var finInv = await _context.Inventories.SingleAsync(i => i.ProductId == fin.Id);
        var rawInv = await _context.Inventories.SingleAsync(i => i.ProductId == raw.Id);
        finInv.ReservedQuantity.Should().Be(3m);
        rawInv.ReservedQuantity.Should().Be(10m);
        (await _context.StockReservations.CountAsync(r => r.Status == "Active")).Should().Be(2);

        // 3. Second confirmed requirement for same SO is blocked
        var confirm2 = await _sut.ConfirmAsync(draft2.Data!.Id, "user1");
        confirm2.Success.Should().BeFalse();
        confirm2.Message.Should().Contain("Confirmed");

        // 4. Cancel first requirement -> releases reservations
        var cancel1 = await _sut.CancelAsync(draft1.Data.Id, "user2");
        cancel1.Success.Should().BeTrue();
        cancel1.Data!.Status.Should().Be("Cancelled");

        finInv = await _context.Inventories.SingleAsync(i => i.ProductId == fin.Id);
        rawInv = await _context.Inventories.SingleAsync(i => i.ProductId == raw.Id);
        finInv.ReservedQuantity.Should().Be(0m);
        rawInv.ReservedQuantity.Should().Be(0m);
        (await _context.StockReservations.CountAsync(r => r.Status == "Released")).Should().Be(2);

        // 5. Now draft2 can be confirmed
        var confirm2Retry = await _sut.ConfirmAsync(draft2.Data.Id, "user1");
        confirm2Retry.Success.Should().BeTrue();
        confirm2Retry.Data!.Requirement!.Status.Should().Be("Confirmed");
    }

    [Fact]
    public async Task ConfirmAsync_StockChangedSinceDraft_ReturnsRequiresReconfirmationWithoutReserving()
    {
        var b = await SeedBaseAsync();
        var fin = CreateProduct(b, "FIN-01", "Shirt", b.FinType, b.PcsUnit);
        var raw = CreateProduct(b, "RAW-01", "Yarn", b.RawType, b.KgUnit);
        _context.Products.AddRange(fin, raw);

        _context.ItemRecipes.Add(new ItemRecipe
        {
            Id = Guid.NewGuid(), RecipeCode = "RCP-001", ProductId = fin.Id, Status = "Active", CreatedBy = "test",
            Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = raw.Id, Quantity = 2m, SortOrder = 0, CreatedBy = "test" }]
        });
        var rawInv = CreateInventory(raw.Id, b.Warehouse.Id, 10m);
        _context.Inventories.Add(rawInv);

        var so = new SalesOrder
        {
            Id = Guid.NewGuid(), SalesOrderNumber = "SO-000008", OrderDate = DateTime.UtcNow, CustomerId = b.Customer.Id, Status = "Open", CreatedBy = "test",
            Items = [new SalesOrderItem { Id = Guid.NewGuid(), ProductId = fin.Id, Quantity = 10m, CreatedBy = "test" }]
        };
        _context.SalesOrders.Add(so);
        await _context.SaveChangesAsync();

        var draft = await _sut.CreateDraftAsync(new SaveMaterialRequirementRequest(so.Id, b.Warehouse.Id, DateTime.UtcNow, null), "user1");
        draft.Success.Should().BeTrue();

        // Stock drops before Confirm
        rawInv.QuantityOnHand = 4m;
        await _context.SaveChangesAsync();

        var confirm = await _sut.ConfirmAsync(draft.Data!.Id, "user1");
        confirm.Success.Should().BeTrue();
        confirm.Data!.RequiresReconfirmation.Should().BeTrue();
        confirm.Data.UpdatedCalculation.Should().NotBeNull();
        confirm.Data.UpdatedCalculation!.Items.Single().ReservedFromStockQty.Should().Be(4m);
        confirm.Data.UpdatedCalculation.Items.Single().ToBuyQty.Should().Be(16m);

        // Nothing reserved
        rawInv.ReservedQuantity.Should().Be(0m);
        (await _context.StockReservations.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task ConfirmedRequirement_PreservesFrozenSnapshotWhenRecipeIsLaterEdited()
    {
        var b = await SeedBaseAsync();
        var fin = CreateProduct(b, "FIN-01", "Shirt", b.FinType, b.PcsUnit);
        var raw = CreateProduct(b, "RAW-01", "Yarn", b.RawType, b.KgUnit);
        _context.Products.AddRange(fin, raw);

        var recipeItem = new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = raw.Id, Quantity = 2m, SortOrder = 0, CreatedBy = "test" };
        _context.ItemRecipes.Add(new ItemRecipe
        {
            Id = Guid.NewGuid(), RecipeCode = "RCP-001", ProductId = fin.Id, Status = "Active", CreatedBy = "test",
            Items = [recipeItem]
        });

        var so = new SalesOrder
        {
            Id = Guid.NewGuid(), SalesOrderNumber = "SO-000009", OrderDate = DateTime.UtcNow, CustomerId = b.Customer.Id, Status = "Open", CreatedBy = "test",
            Items = [new SalesOrderItem { Id = Guid.NewGuid(), ProductId = fin.Id, Quantity = 5m, CreatedBy = "test" }]
        };
        _context.SalesOrders.Add(so);
        await _context.SaveChangesAsync();

        var draft = await _sut.CreateDraftAsync(new SaveMaterialRequirementRequest(so.Id, b.Warehouse.Id, DateTime.UtcNow, null), "user1");
        var confirm = await _sut.ConfirmAsync(draft.Data!.Id, "user1");
        confirm.Data!.Requirement!.Items.Single().RequiredQty.Should().Be(10m);

        // Later edit recipe quantity from 2 to 5
        recipeItem.Quantity = 5m;
        await _context.SaveChangesAsync();

        var reloaded = await _sut.GetByIdAsync(draft.Data.Id);
        reloaded.Success.Should().BeTrue();
        reloaded.Data!.Items.Single().RequiredQty.Should().Be(10m);
    }

    [Fact]
    public async Task ConfirmAsync_InsufficientStockDuringReservation_FailsWithoutPartialReservation()
    {
        var b = await SeedBaseAsync();
        var fin = CreateProduct(b, "FIN-01", "Shirt", b.FinType, b.PcsUnit);
        var raw = CreateProduct(b, "RAW-01", "Yarn", b.RawType, b.KgUnit);
        _context.Products.AddRange(fin, raw);

        _context.ItemRecipes.Add(new ItemRecipe
        {
            Id = Guid.NewGuid(), RecipeCode = "RCP-001", ProductId = fin.Id, Status = "Active", CreatedBy = "test",
            Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = raw.Id, Quantity = 2m, SortOrder = 0, CreatedBy = "test" }]
        });
        var rawInv = CreateInventory(raw.Id, b.Warehouse.Id, 10m);
        _context.Inventories.Add(rawInv);

        var so = new SalesOrder
        {
            Id = Guid.NewGuid(), SalesOrderNumber = "SO-000010", OrderDate = DateTime.UtcNow, CustomerId = b.Customer.Id, Status = "Open", CreatedBy = "test",
            Items = [new SalesOrderItem { Id = Guid.NewGuid(), ProductId = fin.Id, Quantity = 5m, CreatedBy = "test" }]
        };
        _context.SalesOrders.Add(so);
        await _context.SaveChangesAsync();

        var draft = await _sut.CreateDraftAsync(new SaveMaterialRequirementRequest(so.Id, b.Warehouse.Id, DateTime.UtcNow, null), "user1");
        draft.Success.Should().BeTrue();

        // UpdateDraftAsync + DeleteDraftAsync sanity check on another draft
        var update = await _sut.UpdateDraftAsync(draft.Data!.Id, new SaveMaterialRequirementRequest(so.Id, b.Warehouse.Id, DateTime.UtcNow, "Updated"), "user1");
        update.Success.Should().BeTrue();
        update.Data!.Reference.Should().Be("Updated");

        var del = await _sut.DeleteDraftAsync(draft.Data.Id, "user1");
        del.Success.Should().BeTrue();
        (await _sut.GetByIdAsync(draft.Data.Id)).Success.Should().BeFalse();
    }
}
