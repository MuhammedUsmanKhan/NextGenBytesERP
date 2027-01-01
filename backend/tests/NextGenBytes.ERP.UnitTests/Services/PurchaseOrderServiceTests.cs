using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using NextGenBytes.ERP.Application.Common.Interfaces;
using NextGenBytes.ERP.Application.Production.DTOs;
using NextGenBytes.ERP.Application.Purchases.DTOs;
using NextGenBytes.ERP.Domain.Definitions;
using NextGenBytes.ERP.Domain.Production;
using NextGenBytes.ERP.Domain.Products;
using NextGenBytes.ERP.Domain.SalesOrders;
using NextGenBytes.ERP.Infrastructure.Persistence;
using NextGenBytes.ERP.Infrastructure.Production.Services;
using NextGenBytes.ERP.Infrastructure.Purchases.Services;

namespace NextGenBytes.ERP.UnitTests.Services;

public sealed class PurchaseOrderServiceTests
{
    private readonly AppDbContext _context;
    private readonly Mock<ISequenceService> _sequenceMock;
    private readonly PurchaseOrderService _poSut;
    private readonly MaterialRequirementService _mrSut;
    private int _poSeq;
    private int _grnSeq;
    private int _mrSeq;

    public PurchaseOrderServiceTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new AppDbContext(options);
        _sequenceMock = new Mock<ISequenceService>();
        _sequenceMock
            .Setup(s => s.GetNextSequenceAsync("PurchaseOrder", "DEFAULT", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++_poSeq);
        _sequenceMock
            .Setup(s => s.GetNextSequenceAsync("GoodsReceipt", "DEFAULT", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++_grnSeq);
        _sequenceMock
            .Setup(s => s.GetNextSequenceAsync("MaterialRequirement", "DEFAULT", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++_mrSeq);

        _poSut = new PurchaseOrderService(_context, _sequenceMock.Object);
        _mrSut = new MaterialRequirementService(_context, _sequenceMock.Object);
    }

    private sealed record BaseSeed(
        Warehouse Warehouse,
        Customer Customer,
        Vendor VendorA,
        Vendor VendorB,
        Unit KgUnit,
        Unit PcsUnit,
        ProductType FinType,
        ProductType RawType,
        ProductType PackType,
        MainCategory Category);

    private async Task<BaseSeed> SeedBaseAsync()
    {
        var warehouse = new Warehouse { Id = Guid.NewGuid(), Code = "WH-001", Name = "Factory", Status = "Active", CreatedBy = "test" };
        var customer = new Customer { Id = Guid.NewGuid(), CustomerCode = "CUST-001", CompanyName = "Acme Pharma", Status = "Active", CreatedBy = "test" };
        var vendorA = new Vendor { Id = Guid.NewGuid(), VendorCode = "VND-001", CompanyName = "A.J Containers Pvt. Ltd", Address = "Plot 12 Industrial Area", Status = "Active", CreatedBy = "test" };
        var vendorB = new Vendor { Id = Guid.NewGuid(), VendorCode = "VND-002", CompanyName = "Pak Poly Industries", Address = "Site Phase II", Status = "Active", CreatedBy = "test" };
        var kgUnit = new Unit { Id = Guid.NewGuid(), Code = "KG", Name = "Kilogram", ShortName = "KG", DecimalPlaces = 3, Status = "Active", CreatedBy = "test" };
        var pcsUnit = new Unit { Id = Guid.NewGuid(), Code = "PCS", Name = "Piece", ShortName = "PCS", DecimalPlaces = 0, Status = "Active", CreatedBy = "test" };
        var finType = new ProductType { Id = Guid.NewGuid(), Code = "FIN", Name = "Finished Goods", CodePrefix = 2000000, Status = "Active", CreatedBy = "test" };
        var rawType = new ProductType { Id = Guid.NewGuid(), Code = "RAW", Name = "Raw Material", CodePrefix = 1000000, Status = "Active", CreatedBy = "test" };
        var packType = new ProductType { Id = Guid.NewGuid(), Code = "PACK", Name = "Packing Material", CodePrefix = 4000000, Status = "Active", CreatedBy = "test" };
        var category = new MainCategory { Id = Guid.NewGuid(), Code = "CAT-001", Name = "General", Status = "Active", CreatedBy = "test" };

        _context.Warehouses.Add(warehouse);
        _context.Customers.Add(customer);
        _context.Vendors.AddRange(vendorA, vendorB);
        _context.Units.AddRange(kgUnit, pcsUnit);
        _context.ProductTypes.AddRange(finType, rawType, packType);
        _context.MainCategories.Add(category);
        await _context.SaveChangesAsync();

        return new BaseSeed(warehouse, customer, vendorA, vendorB, kgUnit, pcsUnit, finType, rawType, packType, category);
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

    private async Task<MaterialRequirementResponse> CreateAndConfirmMrAsync(
        BaseSeed b,
        string soNumber,
        Product finishedProduct,
        decimal orderQty,
        bool countOpenPOs = true)
    {
        var so = new SalesOrder
        {
            Id = Guid.NewGuid(),
            SalesOrderNumber = soNumber,
            OrderDate = DateTime.UtcNow,
            CustomerId = b.Customer.Id,
            WarehouseId = b.Warehouse.Id,
            Status = "Open",
            CreatedBy = "test",
            Items = [new SalesOrderItem { Id = Guid.NewGuid(), ProductId = finishedProduct.Id, Quantity = orderQty, CreatedBy = "test" }]
        };
        _context.SalesOrders.Add(so);
        await _context.SaveChangesAsync();

        var draft = await _mrSut.CreateDraftAsync(
            new SaveMaterialRequirementRequest(so.Id, b.Warehouse.Id, DateTime.UtcNow.Date, null, true, true, true, countOpenPOs),
            "planner");
        draft.Success.Should().BeTrue();

        var confirm = await _mrSut.ConfirmAsync(draft.Data!.Id, "planner");
        confirm.Success.Should().BeTrue();
        confirm.Data!.RequiresReconfirmation.Should().BeFalse();
        return confirm.Data.Requirement!;
    }

    [Fact]
    public async Task MultiVendorSplit_TracksAlreadyOnPo_BlocksRepeatedFullyOrderedItem_AndDefaultsDescription()
    {
        var b = await SeedBaseAsync();
        var fin = CreateProduct(b, "2000001", "Applicator Set", b.FinType, b.PcsUnit);
        var hdpe = CreateProduct(b, "1000001", "HDPE Blow 5502", b.RawType, b.KgUnit);
        var carton = CreateProduct(b, "4000001", "Master Carton", b.PackType, b.PcsUnit);
        var tape = CreateProduct(b, "4000002", "Tape Plastic", b.PackType, b.PcsUnit);
        _context.Products.AddRange(fin, hdpe, carton, tape);

        // Order 100 PCS -> needs 100 KG HDPE, 500 PCS Carton, 20 PCS Tape
        _context.ItemRecipes.Add(new ItemRecipe
        {
            Id = Guid.NewGuid(),
            RecipeCode = "RCP-000001",
            ProductId = fin.Id,
            Status = "Active",
            CreatedBy = "test",
            Items =
            [
                new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = hdpe.Id, Quantity = 1m, Wastage = 0m, SortOrder = 0, CreatedBy = "test" },
                new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = carton.Id, Quantity = 5m, Wastage = 0m, SortOrder = 1, CreatedBy = "test" },
                new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = tape.Id, Quantity = 0.2m, Wastage = 0m, SortOrder = 2, CreatedBy = "test" }
            ]
        });
        await _context.SaveChangesAsync();

        var mr = await CreateAndConfirmMrAsync(b, "SO-000001", fin, 100m);
        var hdpeMrItem = mr.Items.Single(i => i.ProductId == hdpe.Id);
        var cartonMrItem = mr.Items.Single(i => i.ProductId == carton.Id);
        var tapeMrItem = mr.Items.Single(i => i.ProductId == tape.Id);

        // Vendor A orders full HDPE (100) + partial Carton (200 of 500) with null descriptions -> defaults to Product.Name
        var poA = await _poSut.CreateDraftAsync(new SavePurchaseOrderRequest(
            VendorId: b.VendorA.Id,
            VendorAddress: null,
            WarehouseId: b.Warehouse.Id,
            OrderDate: DateTime.UtcNow.Date,
            ExpectedDeliveryDate: DateTime.UtcNow.Date.AddDays(7),
            PaymentTerms: "30 days",
            Reference: null,
            Remarks: null,
            Items:
            [
                new(hdpe.Id, hdpeMrItem.Id, null, null, 100m, 300m),
                new(carton.Id, cartonMrItem.Id, null, "  ", 200m, 50m)
            ]), "buyer");

        poA.Success.Should().BeTrue();
        poA.Data!.VendorAddress.Should().Be("Plot 12 Industrial Area");
        poA.Data.Items[0].Description.Should().Be("HDPE Blow 5502");
        poA.Data.Items[1].Description.Should().Be("Master Carton");

        // Check BOM picker for Vendor B (even while PO A is still Draft)
        var bomItems = await _poSut.GetBomItemsAsync(mr.Id);
        bomItems.Success.Should().BeTrue();
        var hdpeBom = bomItems.Data!.Single(x => x.ProductId == hdpe.Id);
        hdpeBom.IsFullyOrdered.Should().BeTrue();
        hdpeBom.PendingQty.Should().Be(0m);

        var cartonBom = bomItems.Data!.Single(x => x.ProductId == carton.Id);
        cartonBom.AlreadyOnPoQty.Should().Be(200m);
        cartonBom.PendingQty.Should().Be(300m);
        cartonBom.IsFullyOrdered.Should().BeFalse();

        // Trying to order HDPE again for Vendor B must fail
        var repeatFail = await _poSut.CreateDraftAsync(new SavePurchaseOrderRequest(
            b.VendorB.Id, null, b.Warehouse.Id, DateTime.UtcNow.Date, null, null, null, null,
            [new(hdpe.Id, hdpeMrItem.Id, null, null, 10m, 300m)]), "buyer");
        repeatFail.Success.Should().BeFalse();
        repeatFail.Message.Should().Contain("already fully ordered");

        // Duplicate BOM item on the same PO must fail
        var dupLineFail = await _poSut.CreateDraftAsync(new SavePurchaseOrderRequest(
            b.VendorB.Id, null, b.Warehouse.Id, DateTime.UtcNow.Date, null, null, null, null,
            [
                new(tape.Id, tapeMrItem.Id, null, null, 10m, 20m),
                new(tape.Id, tapeMrItem.Id, null, null, 10m, 20m)
            ]), "buyer");
        dupLineFail.Success.Should().BeFalse();
        dupLineFail.Message.Should().Contain("Duplicate");

        // Vendor B successfully orders remaining Carton (300) + Tape (20)
        var poB = await _poSut.CreateDraftAsync(new SavePurchaseOrderRequest(
            b.VendorB.Id, null, b.Warehouse.Id, DateTime.UtcNow.Date, null, null, null, null,
            [
                new(carton.Id, cartonMrItem.Id, null, null, 300m, 55m),
                new(tape.Id, tapeMrItem.Id, null, null, 20m, 15m)
            ]), "buyer");
        poB.Success.Should().BeTrue();
    }

    [Fact]
    public async Task CapsTest_OrderANeeds1000_PoOf1500PlacedAndApproved_OrderBNeeds1000_ToBuyIs500()
    {
        var b = await SeedBaseAsync();
        var finA = CreateProduct(b, "2000010", "Product A", b.FinType, b.PcsUnit);
        var finB = CreateProduct(b, "2000011", "Product B", b.FinType, b.PcsUnit);
        var resin = CreateProduct(b, "1000010", "PP Resin", b.RawType, b.KgUnit);
        _context.Products.AddRange(finA, finB, resin);

        _context.ItemRecipes.AddRange(
            new ItemRecipe
            {
                Id = Guid.NewGuid(), RecipeCode = "RCP-000010", ProductId = finA.Id, Status = "Active", CreatedBy = "test",
                Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = resin.Id, Quantity = 1m, Wastage = 0m, SortOrder = 0, CreatedBy = "test" }]
            },
            new ItemRecipe
            {
                Id = Guid.NewGuid(), RecipeCode = "RCP-000011", ProductId = finB.Id, Status = "Active", CreatedBy = "test",
                Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = resin.Id, Quantity = 1m, Wastage = 0m, SortOrder = 0, CreatedBy = "test" }]
            });
        await _context.SaveChangesAsync();

        // Order A needs 1000 KG resin
        var mrA = await CreateAndConfirmMrAsync(b, "SO-000010", finA, 1000m);
        var mrAResin = mrA.Items.Single();
        mrAResin.ToBuyQty.Should().Be(1000m);

        // PO of 1500 placed for Order A and approved -> 1000 claimed by A, 500 free incoming
        var po = await _poSut.CreateDraftAsync(new SavePurchaseOrderRequest(
            b.VendorA.Id, null, b.Warehouse.Id, DateTime.UtcNow.Date, null, null, null, null,
            [new(resin.Id, mrAResin.Id, null, null, 1500m, 250m)]), "buyer");
        po.Success.Should().BeTrue();

        var approved = await _poSut.ApproveAsync(po.Data!.Id, "approver");
        approved.Success.Should().BeTrue();
        approved.Data!.Items.Single().ClaimedQuantity.Should().Be(1000m);

        // Order B needs 1000 KG resin with no stock -> CountOpenPOs = true => ToBuy = 500
        var soB = new SalesOrder
        {
            Id = Guid.NewGuid(), SalesOrderNumber = "SO-000011", OrderDate = DateTime.UtcNow, CustomerId = b.Customer.Id, WarehouseId = b.Warehouse.Id, Status = "Open", CreatedBy = "test",
            Items = [new SalesOrderItem { Id = Guid.NewGuid(), ProductId = finB.Id, Quantity = 1000m, CreatedBy = "test" }]
        };
        _context.SalesOrders.Add(soB);
        await _context.SaveChangesAsync();

        var calcB = await _mrSut.CalculateAsync(new CalculateMaterialRequirementRequest(soB.Id, b.Warehouse.Id, true, true, true, CountOpenPOs: true));
        calcB.Success.Should().BeTrue();
        var bItem = calcB.Data!.Items.Single();
        bItem.OnOrderFreeQty.Should().Be(500m);
        bItem.ToBuyQty.Should().Be(500m);

        // With CountOpenPOs = false => OnOrderFree = 0, ToBuy = 1000
        var calcBNoPo = await _mrSut.CalculateAsync(new CalculateMaterialRequirementRequest(soB.Id, b.Warehouse.Id, true, true, true, CountOpenPOs: false));
        calcBNoPo.Data!.Items.Single().OnOrderFreeQty.Should().Be(0m);
        calcBNoPo.Data.Items.Single().ToBuyQty.Should().Be(1000m);
    }

    [Fact]
    public async Task PartialAndFullReceipt_ConvertsClaimedGoodsIntoReservedStock()
    {
        var b = await SeedBaseAsync();
        var fin = CreateProduct(b, "2000020", "Bottle", b.FinType, b.PcsUnit);
        var hdpe = CreateProduct(b, "1000020", "HDPE", b.RawType, b.KgUnit);
        _context.Products.AddRange(fin, hdpe);

        _context.ItemRecipes.Add(new ItemRecipe
        {
            Id = Guid.NewGuid(), RecipeCode = "RCP-000020", ProductId = fin.Id, Status = "Active", CreatedBy = "test",
            Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = hdpe.Id, Quantity = 1m, Wastage = 0m, SortOrder = 0, CreatedBy = "test" }]
        });
        await _context.SaveChangesAsync();

        var mr = await CreateAndConfirmMrAsync(b, "SO-000020", fin, 1000m);
        var mrItem = mr.Items.Single();

        var po = await _poSut.CreateDraftAsync(new SavePurchaseOrderRequest(
            b.VendorA.Id, null, b.Warehouse.Id, DateTime.UtcNow.Date, null, null, null, null,
            [new(hdpe.Id, mrItem.Id, null, null, 1000m, 200m)]), "buyer");
        await _poSut.ApproveAsync(po.Data!.Id, "approver");
        var poItemId = po.Data.Items.Single().Id;

        // Partial receipt of 400
        var rec1 = await _poSut.ReceiveAsync(po.Data.Id, new ReceivePurchaseOrderRequest(
            DateTime.UtcNow.Date, "Batch 1", [new(poItemId, 400m)]), "receiver");
        rec1.Success.Should().BeTrue();
        rec1.Data!.Status.Should().Be("PartiallyReceived");

        var inv1 = await _context.Inventories.AsNoTracking().SingleAsync(x => x.ProductId == hdpe.Id && x.WarehouseId == b.Warehouse.Id);
        inv1.QuantityOnHand.Should().Be(400m);
        inv1.ReservedQuantity.Should().Be(400m);

        var claim1 = await _context.PurchaseOrderClaims.AsNoTracking().SingleAsync(c => c.PurchaseOrderItemId == poItemId);
        claim1.Status.Should().Be("Active");
        claim1.ConvertedToReservationQty.Should().Be(400m);

        // Second receipt of remaining 600
        var rec2 = await _poSut.ReceiveAsync(po.Data.Id, new ReceivePurchaseOrderRequest(
            DateTime.UtcNow.Date, "Batch 2", [new(poItemId, 600m)]), "receiver");
        rec2.Success.Should().BeTrue();
        rec2.Data!.Status.Should().Be("Closed");

        var inv2 = await _context.Inventories.AsNoTracking().SingleAsync(x => x.ProductId == hdpe.Id && x.WarehouseId == b.Warehouse.Id);
        inv2.QuantityOnHand.Should().Be(1000m);
        inv2.ReservedQuantity.Should().Be(1000m);

        var claim2 = await _context.PurchaseOrderClaims.AsNoTracking().SingleAsync(c => c.PurchaseOrderItemId == poItemId);
        claim2.Status.Should().Be("Fulfilled");
        claim2.ConvertedToReservationQty.Should().Be(1000m);

        var reservation = await _context.StockReservations.AsNoTracking().SingleAsync(r => r.ReferenceId == mr.Id && r.ProductId == hdpe.Id);
        reservation.ReservedQuantity.Should().Be(1000m);
        reservation.Status.Should().Be("Active");
    }

    [Fact]
    public async Task CancelPoAndCancelMr_ReleasesClaimsAndRestoresBomPending()
    {
        var b = await SeedBaseAsync();
        var finA = CreateProduct(b, "2000030", "Item A", b.FinType, b.PcsUnit);
        var finB = CreateProduct(b, "2000031", "Item B", b.FinType, b.PcsUnit);
        var raw = CreateProduct(b, "1000030", "Raw X", b.RawType, b.KgUnit);
        _context.Products.AddRange(finA, finB, raw);

        _context.ItemRecipes.AddRange(
            new ItemRecipe
            {
                Id = Guid.NewGuid(), RecipeCode = "RCP-000030", ProductId = finA.Id, Status = "Active", CreatedBy = "test",
                Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = raw.Id, Quantity = 1m, Wastage = 0m, SortOrder = 0, CreatedBy = "test" }]
            },
            new ItemRecipe
            {
                Id = Guid.NewGuid(), RecipeCode = "RCP-000031", ProductId = finB.Id, Status = "Active", CreatedBy = "test",
                Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = raw.Id, Quantity = 1m, Wastage = 0m, SortOrder = 0, CreatedBy = "test" }]
            });
        await _context.SaveChangesAsync();

        var mrA = await CreateAndConfirmMrAsync(b, "SO-000030", finA, 500m);
        var mrAItem = mrA.Items.Single();

        // Create and approve PO for mrA -> then cancel PO -> mrA item becomes Pending again
        var po1 = await _poSut.CreateDraftAsync(new SavePurchaseOrderRequest(
            b.VendorA.Id, null, b.Warehouse.Id, DateTime.UtcNow.Date, null, null, null, null,
            [new(raw.Id, mrAItem.Id, null, null, 500m, 100m)]), "buyer");
        await _poSut.ApproveAsync(po1.Data!.Id, "approver");

        var cancelPo = await _poSut.CancelAsync(po1.Data.Id, "approver");
        cancelPo.Success.Should().BeTrue();
        cancelPo.Data!.Status.Should().Be("Cancelled");

        var bomAfterCancel = await _poSut.GetBomItemsAsync(mrA.Id);
        bomAfterCancel.Data!.Single().PendingQty.Should().Be(500m);
        bomAfterCancel.Data.Single().IsFullyOrdered.Should().BeFalse();

        // Re-order 500 on PO2 & approve -> then cancel MR-A -> PO2's 500 becomes free for MR-B
        var po2 = await _poSut.CreateDraftAsync(new SavePurchaseOrderRequest(
            b.VendorB.Id, null, b.Warehouse.Id, DateTime.UtcNow.Date, null, null, null, null,
            [new(raw.Id, mrAItem.Id, null, null, 500m, 100m)]), "buyer");
        await _poSut.ApproveAsync(po2.Data!.Id, "approver");

        var cancelMr = await _mrSut.CancelAsync(mrA.Id, "planner");
        cancelMr.Success.Should().BeTrue();

        var soB = new SalesOrder
        {
            Id = Guid.NewGuid(), SalesOrderNumber = "SO-000031", OrderDate = DateTime.UtcNow, CustomerId = b.Customer.Id, WarehouseId = b.Warehouse.Id, Status = "Open", CreatedBy = "test",
            Items = [new SalesOrderItem { Id = Guid.NewGuid(), ProductId = finB.Id, Quantity = 500m, CreatedBy = "test" }]
        };
        _context.SalesOrders.Add(soB);
        await _context.SaveChangesAsync();

        var calcB = await _mrSut.CalculateAsync(new CalculateMaterialRequirementRequest(soB.Id, b.Warehouse.Id, true, true, true, CountOpenPOs: true));
        calcB.Data!.Items.Single().OnOrderFreeQty.Should().Be(500m);
        calcB.Data.Items.Single().ToBuyQty.Should().Be(0m);
    }
}
