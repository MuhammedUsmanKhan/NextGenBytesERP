using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using NextGenBytes.ERP.Application.Common.Interfaces;
using NextGenBytes.ERP.Application.Production.DTOs;
using NextGenBytes.ERP.Application.Purchases.DTOs;
using NextGenBytes.ERP.Domain.Definitions;
using NextGenBytes.ERP.Domain.Inventory;
using NextGenBytes.ERP.Domain.Production;
using NextGenBytes.ERP.Domain.Products;
using NextGenBytes.ERP.Domain.SalesOrders;
using NextGenBytes.ERP.Infrastructure.Persistence;
using NextGenBytes.ERP.Infrastructure.Production.Services;
using NextGenBytes.ERP.Infrastructure.Purchases.Services;

namespace NextGenBytes.ERP.UnitTests.Services;

public sealed class GoodsReceiptServiceTests
{
    private readonly AppDbContext _context;
    private readonly Mock<ISequenceService> _sequenceMock;
    private readonly GoodsReceiptService _grnSut;
    private readonly PurchaseOrderService _poSut;
    private readonly MaterialRequirementService _mrSut;
    private int _poSeq;
    private int _grnSeq;
    private int _mrSeq;

    public GoodsReceiptServiceTests()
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
            .Setup(s => s.PeekNextSequenceAsync("GoodsReceipt", "DEFAULT", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _grnSeq + 1);
        _sequenceMock
            .Setup(s => s.GetNextSequenceAsync("MaterialRequirement", "DEFAULT", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++_mrSeq);

        _grnSut = new GoodsReceiptService(_context, _sequenceMock.Object);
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
        MainCategory Category);

    private async Task<BaseSeed> SeedBaseAsync()
    {
        var warehouse = new Warehouse { Id = Guid.NewGuid(), Code = "WH-001", Name = "Factory", Status = "Active", CreatedBy = "test" };
        var customer = new Customer { Id = Guid.NewGuid(), CustomerCode = "CUST-001", CompanyName = "Acme Pharma", Status = "Active", CreatedBy = "test" };
        var vendorA = new Vendor { Id = Guid.NewGuid(), VendorCode = "VND-001", CompanyName = "Pak Petrochemical Industries", Address = "Plot 12 Industrial Area", Status = "Active", CreatedBy = "test" };
        var vendorB = new Vendor { Id = Guid.NewGuid(), VendorCode = "VND-002", CompanyName = "Universal Packaging Ltd", Address = "Site Phase II", Status = "Active", CreatedBy = "test" };
        var kgUnit = new Unit { Id = Guid.NewGuid(), Code = "KG", Name = "Kilogram", ShortName = "KG", DecimalPlaces = 3, Status = "Active", CreatedBy = "test" };
        var pcsUnit = new Unit { Id = Guid.NewGuid(), Code = "PCS", Name = "Piece", ShortName = "PCS", DecimalPlaces = 0, Status = "Active", CreatedBy = "test" };
        var finType = new ProductType { Id = Guid.NewGuid(), Code = "FIN", Name = "Finished Goods", CodePrefix = 2000000, Status = "Active", CreatedBy = "test" };
        var rawType = new ProductType { Id = Guid.NewGuid(), Code = "RAW", Name = "Raw Material", CodePrefix = 1000000, Status = "Active", CreatedBy = "test" };
        var category = new MainCategory { Id = Guid.NewGuid(), Code = "CAT-001", Name = "General", Status = "Active", CreatedBy = "test" };

        _context.Warehouses.Add(warehouse);
        _context.Customers.Add(customer);
        _context.Vendors.AddRange(vendorA, vendorB);
        _context.Units.AddRange(kgUnit, pcsUnit);
        _context.ProductTypes.AddRange(finType, rawType);
        _context.MainCategories.Add(category);
        await _context.SaveChangesAsync();

        return new BaseSeed(warehouse, customer, vendorA, vendorB, kgUnit, pcsUnit, finType, rawType, category);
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

    private async Task<PurchaseOrderResponse> CreateApprovedPoAsync(
        BaseSeed b,
        Vendor vendor,
        DateTime orderDate,
        params (Product Product, decimal Qty, decimal Rate, Guid? MrItemId)[] lines)
    {
        var req = new SavePurchaseOrderRequest(
            vendor.Id,
            vendor.Address,
            b.Warehouse.Id,
            orderDate,
            null,
            "30 days",
            "REF-01",
            "Test PO",
            lines.Select(l => new SavePurchaseOrderItemRequest(l.Product.Id, l.MrItemId, null, l.Product.Name, l.Qty, l.Rate)).ToList());

        var draft = await _poSut.CreateDraftAsync(req, "buyer");
        draft.Success.Should().BeTrue(draft.Message);
        var approved = await _poSut.ApproveAsync(draft.Data!.Id, "approver");
        approved.Success.Should().BeTrue(approved.Message);
        return approved.Data!;
    }

    private async Task<MaterialRequirementResponse> CreateAndConfirmMrAsync(
        BaseSeed b, string soNumber, Product finProduct, decimal orderQty)
    {
        var so = new SalesOrder
        {
            Id = Guid.NewGuid(),
            SalesOrderNumber = soNumber,
            OrderDate = DateTime.UtcNow.Date.AddDays(-2),
            CustomerId = b.Customer.Id,
            WarehouseId = b.Warehouse.Id,
            Status = "Open",
            CreatedBy = "test",
            Items = [new SalesOrderItem { Id = Guid.NewGuid(), ProductId = finProduct.Id, Quantity = orderQty, CreatedBy = "test" }]
        };
        _context.SalesOrders.Add(so);
        await _context.SaveChangesAsync();

        var save = await _mrSut.CreateDraftAsync(new SaveMaterialRequirementRequest(
            so.Id, b.Warehouse.Id, DateTime.UtcNow.Date, null, true, true, true, true), "planner");
        save.Success.Should().BeTrue(save.Message);

        var confirm = await _mrSut.ConfirmAsync(save.Data!.Id, "planner");
        confirm.Success.Should().BeTrue(confirm.Message);
        return confirm.Data!.Requirement!;
    }

    [Fact]
    public async Task GRN01_FullReceipt_ClosesPoUpdatesStockAndAverageCost()
    {
        var b = await SeedBaseAsync();
        var raw = CreateProduct(b, "1000103", "HIPS 850", b.RawType, b.KgUnit);
        _context.Products.Add(raw);
        await _context.SaveChangesAsync();

        var po = await CreateApprovedPoAsync(b, b.VendorA, DateTime.UtcNow.Date.AddDays(-1), (raw, 1000m, 250m, null));
        var poLine = po.Items.Single();

        var res = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-001", "LEA-123", null, null, "Good",
            null, null, [new(poLine.Id, "HIPS 850", "LOT-1", 1000m)]), "receiver");

        res.Success.Should().BeTrue(res.Message);
        res.Data!.ReceiptNumber.Should().Be("GRN-000001");
        res.Data.Status.Should().Be("Received");
        res.Data.PurchaseOrderStatus.Should().Be("Closed");
        res.Data.HasOverReceiptWarning.Should().BeFalse();

        var poAfter = await _poSut.GetByIdAsync(po.Id);
        poAfter.Data!.Status.Should().Be("Closed");
        poAfter.Data.Items.Single().PendingToReceiveQty.Should().Be(0m);

        var inv = await _context.Inventories.AsNoTracking().SingleAsync(x => x.ProductId == raw.Id && x.WarehouseId == b.Warehouse.Id);
        inv.QuantityOnHand.Should().Be(1000m);
        inv.AverageCost.Should().Be(250m);
    }

    [Fact]
    public async Task GRN02_PartialReceipt_LeavesBalanceAndMarksPoPartiallyReceived()
    {
        var b = await SeedBaseAsync();
        var raw = CreateProduct(b, "1000104", "HDPE", b.RawType, b.KgUnit);
        _context.Products.Add(raw);
        await _context.SaveChangesAsync();

        var po = await CreateApprovedPoAsync(b, b.VendorA, DateTime.UtcNow.Date.AddDays(-1), (raw, 1000m, 300m, null));
        var poLine = po.Items.Single();

        var res = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-002", null, null, null, null,
            null, null, [new(poLine.Id, "HDPE", null, 400m)]), "receiver");

        res.Success.Should().BeTrue(res.Message);
        res.Data!.PurchaseOrderStatus.Should().Be("PartiallyReceived");

        var poAfter = await _poSut.GetByIdAsync(po.Id);
        poAfter.Data!.Status.Should().Be("PartiallyReceived");
        poAfter.Data.Items.Single().ReceivedQuantity.Should().Be(400m);
        poAfter.Data.Items.Single().PendingToReceiveQty.Should().Be(600m);
    }

    [Fact]
    public async Task GRN03_RemovedRows_ReceivesOnlyRemainingRows()
    {
        var b = await SeedBaseAsync();
        var raw1 = CreateProduct(b, "1000105", "Item One", b.RawType, b.KgUnit);
        var raw2 = CreateProduct(b, "1000106", "Item Two", b.RawType, b.PcsUnit);
        _context.Products.AddRange(raw1, raw2);
        await _context.SaveChangesAsync();

        var po = await CreateApprovedPoAsync(b, b.VendorA, DateTime.UtcNow.Date.AddDays(-1),
            (raw1, 500m, 100m, null), (raw2, 200m, 50m, null));

        var line1 = po.Items[0];
        var res = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-003", null, null, null, null,
            null, null, [new(line1.Id, "Item One", null, 500m)]), "receiver");

        res.Success.Should().BeTrue();
        res.Data!.Items.Should().ContainSingle();
        res.Data.PurchaseOrderStatus.Should().Be("PartiallyReceived");

        var poAfter = await _poSut.GetByIdAsync(po.Id);
        poAfter.Data!.Items[0].PendingToReceiveQty.Should().Be(0m);
        poAfter.Data.Items[1].PendingToReceiveQty.Should().Be(200m);
    }

    [Fact]
    public async Task GRN04_PartialPlusRemovedRow_MaintainsExactBalances()
    {
        var b = await SeedBaseAsync();
        var raw1 = CreateProduct(b, "1000107", "Item A", b.RawType, b.KgUnit);
        var raw2 = CreateProduct(b, "1000108", "Item B", b.RawType, b.PcsUnit);
        _context.Products.AddRange(raw1, raw2);
        await _context.SaveChangesAsync();

        var po = await CreateApprovedPoAsync(b, b.VendorA, DateTime.UtcNow.Date.AddDays(-1),
            (raw1, 500m, 100m, null), (raw2, 200m, 50m, null));

        var res = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-004", null, null, null, null,
            null, null, [new(po.Items[0].Id, "Item A", null, 150m)]), "receiver");

        res.Success.Should().BeTrue();
        var poAfter = await _poSut.GetByIdAsync(po.Id);
        poAfter.Data!.Items[0].PendingToReceiveQty.Should().Be(350m);
        poAfter.Data.Items[1].PendingToReceiveQty.Should().Be(200m);
    }

    [Fact]
    public async Task GRN05_OverReceipt_WarnsSavesFullQtyAndClampsBalanceAtZero()
    {
        var b = await SeedBaseAsync();
        var raw = CreateProduct(b, "1000109", "Resin", b.RawType, b.KgUnit);
        _context.Products.Add(raw);
        await _context.SaveChangesAsync();

        var po = await CreateApprovedPoAsync(b, b.VendorA, DateTime.UtcNow.Date.AddDays(-1), (raw, 100m, 200m, null));
        var poLine = po.Items.Single();

        var res = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-005", null, null, null, null,
            null, null, [new(poLine.Id, "Resin", null, 125m)]), "receiver");

        res.Success.Should().BeTrue();
        res.Data!.HasOverReceiptWarning.Should().BeTrue();
        res.Data.Warnings.Should().Contain(w => w.Contains("Over-receipt warning"));
        res.Data.PurchaseOrderStatus.Should().Be("Closed");

        var inv = await _context.Inventories.AsNoTracking().SingleAsync(x => x.ProductId == raw.Id && x.WarehouseId == b.Warehouse.Id);
        inv.QuantityOnHand.Should().Be(125m);

        var poAfter = await _poSut.GetByIdAsync(po.Id);
        poAfter.Data!.Items.Single().ReceivedQuantity.Should().Be(125m);
        poAfter.Data.Items.Single().PendingToReceiveQty.Should().Be(0m);
    }

    [Fact]
    public async Task GRN06_MultipleGrnsClosePo_AndExcludeFromEligibleList()
    {
        var b = await SeedBaseAsync();
        var raw = CreateProduct(b, "1000110", "Poly", b.RawType, b.KgUnit);
        _context.Products.Add(raw);
        await _context.SaveChangesAsync();

        var po = await CreateApprovedPoAsync(b, b.VendorA, DateTime.UtcNow.Date.AddDays(-2), (raw, 1000m, 150m, null));
        var poLine = po.Items.Single();

        var grn1 = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-006A", null, null, null, null,
            null, null, [new(poLine.Id, "Poly", null, 600m)]), "receiver");
        grn1.Success.Should().BeTrue();

        var eligibleMid = await _grnSut.GetEligiblePurchaseOrdersAsync(b.VendorA.Id);
        eligibleMid.Data!.Should().ContainSingle(p => p.Id == po.Id && p.Items.Single().OrderBalanceQuantity == 400m);

        var grn2 = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-006B", null, null, null, null,
            null, null, [new(poLine.Id, "Poly", null, 400m)]), "receiver");
        grn2.Success.Should().BeTrue();
        grn2.Data!.PurchaseOrderStatus.Should().Be("Closed");

        var eligibleAfter = await _grnSut.GetEligiblePurchaseOrdersAsync(b.VendorA.Id);
        eligibleAfter.Data!.Should().BeEmpty();
    }

    [Fact]
    public async Task GRN07_InvalidQuantityEmptyOrDates_AreBlocked()
    {
        var b = await SeedBaseAsync();
        var raw = CreateProduct(b, "1000111", "Film", b.RawType, b.KgUnit);
        _context.Products.Add(raw);
        await _context.SaveChangesAsync();

        var poOrderDate = DateTime.UtcNow.Date.AddDays(-1);
        var po = await CreateApprovedPoAsync(b, b.VendorA, poOrderDate, (raw, 100m, 50m, null));
        var poLine = po.Items.Single();

        var emptyRes = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-007", null, null, null, null,
            null, null, []), "receiver");
        emptyRes.Success.Should().BeFalse();

        var zeroRes = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-007", null, null, null, null,
            null, null, [new(poLine.Id, "Film", null, 0m)]), "receiver");
        zeroRes.Success.Should().BeFalse();

        var negRes = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-007", null, null, null, null,
            null, null, [new(poLine.Id, "Film", null, -5m)]), "receiver");
        negRes.Success.Should().BeFalse();

        var missingDcRes = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "   ", null, null, null, null,
            null, null, [new(poLine.Id, "Film", null, 10m)]), "receiver");
        missingDcRes.Success.Should().BeFalse();

        var futureDateRes = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date.AddDays(1), po.Id, b.VendorA.Id, null, "DC-007", null, null, null, null,
            null, null, [new(poLine.Id, "Film", null, 10m)]), "receiver");
        futureDateRes.Success.Should().BeFalse();

        var beforePoRes = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            poOrderDate.AddDays(-1), po.Id, b.VendorA.Id, null, "DC-007", null, null, null, null,
            null, null, [new(poLine.Id, "Film", null, 10m)]), "receiver");
        beforePoRes.Success.Should().BeFalse();
    }

    [Fact]
    public async Task GRN08_VendorMismatchIsBlocked_AndEligiblePosFilterByVendor()
    {
        var b = await SeedBaseAsync();
        var raw = CreateProduct(b, "1000112", "Glue", b.RawType, b.KgUnit);
        _context.Products.Add(raw);
        await _context.SaveChangesAsync();

        var poA = await CreateApprovedPoAsync(b, b.VendorA, DateTime.UtcNow.Date, (raw, 50m, 100m, null));
        var poB = await CreateApprovedPoAsync(b, b.VendorB, DateTime.UtcNow.Date, (raw, 80m, 110m, null));

        var eligibleA = await _grnSut.GetEligiblePurchaseOrdersAsync(b.VendorA.Id);
        eligibleA.Data!.Should().ContainSingle(p => p.Id == poA.Id);
        eligibleA.Data.Should().NotContain(p => p.Id == poB.Id);

        var mismatch = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, poA.Id, b.VendorB.Id, null, "DC-008", null, null, null, null,
            null, null, [new(poA.Items.Single().Id, "Glue", null, 50m)]), "receiver");
        mismatch.Success.Should().BeFalse();
    }

    [Fact]
    public async Task GRN09_DuplicateDcSameVendorWarns_DifferentVendorDoesNotWarn()
    {
        var b = await SeedBaseAsync();
        var raw = CreateProduct(b, "1000113", "Ink", b.RawType, b.KgUnit);
        _context.Products.Add(raw);
        await _context.SaveChangesAsync();

        var poA = await CreateApprovedPoAsync(b, b.VendorA, DateTime.UtcNow.Date, (raw, 100m, 100m, null));
        var poB = await CreateApprovedPoAsync(b, b.VendorB, DateTime.UtcNow.Date, (raw, 100m, 100m, null));

        var grn1 = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, poA.Id, b.VendorA.Id, null, "DC-7788", null, null, null, null,
            null, null, [new(poA.Items.Single().Id, "Ink", null, 40m)]), "receiver");
        grn1.Success.Should().BeTrue();
        grn1.Data!.Warnings.Should().BeEmpty();

        var checkSameVendor = await _grnSut.CheckDuplicateDcAsync(b.VendorA.Id, " dc-7788 ");
        checkSameVendor.Data!.Exists.Should().BeTrue();
        checkSameVendor.Data.MatchingReceiptNumbers.Should().Contain(grn1.Data.ReceiptNumber);

        var checkOtherVendor = await _grnSut.CheckDuplicateDcAsync(b.VendorB.Id, "DC-7788");
        checkOtherVendor.Data!.Exists.Should().BeFalse();

        var grn2 = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, poA.Id, b.VendorA.Id, null, "dc-7788", null, null, null, null,
            null, null, [new(poA.Items.Single().Id, "Ink", null, 60m)]), "receiver");
        grn2.Success.Should().BeTrue();
        grn2.Data!.Warnings.Should().Contain(w => w.Contains("Duplicate DC warning"));
    }

    [Fact]
    public async Task GRN10_EditAndDeleteUnusedGrn_ReversesStockCostClaimsAndPoBalanceWhileKeepingDeletedHistory()
    {
        var b = await SeedBaseAsync();
        var fin = CreateProduct(b, "2000114", "Widget", b.FinType, b.PcsUnit);
        var raw = CreateProduct(b, "1000114", "Raw W", b.RawType, b.KgUnit);
        _context.Products.AddRange(fin, raw);
        _context.ItemRecipes.Add(new ItemRecipe
        {
            Id = Guid.NewGuid(), RecipeCode = "RCP-000114", ProductId = fin.Id, Status = "Active", CreatedBy = "test",
            Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = raw.Id, Quantity = 1m, Wastage = 0m, SortOrder = 0, CreatedBy = "test" }]
        });
        // Seed initial stock (100 @ 100 cost)
        _context.Inventories.Add(new Domain.Inventory.Inventory
        {
            Id = Guid.NewGuid(), ProductId = raw.Id, WarehouseId = b.Warehouse.Id, QuantityOnHand = 100m, ReservedQuantity = 0m, AverageCost = 100m
        });
        await _context.SaveChangesAsync();

        var mr = await CreateAndConfirmMrAsync(b, "SO-000114", fin, 300m); // 100 reserved from stock, 200 to buy
        var mrItem = mr.Items.Single();
        var po = await CreateApprovedPoAsync(b, b.VendorA, DateTime.UtcNow.Date, (raw, 200m, 200m, mrItem.Id));
        var poLine = po.Items.Single();

        // Create GRN for full 200
        var create = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-010", null, null, null, null,
            null, null, [new(poLine.Id, "Raw W", "L1", 200m)]), "receiver");
        create.Success.Should().BeTrue();
        var grnId = create.Data!.Id;

        var invAfterCreate = await _context.Inventories.AsNoTracking().SingleAsync(x => x.ProductId == raw.Id);
        invAfterCreate.QuantityOnHand.Should().Be(300m);
        invAfterCreate.ReservedQuantity.Should().Be(300m);
        invAfterCreate.AverageCost.Should().Be(166.6667m); // (100*100 + 200*200) / 300

        // Edit GRN down to 100
        var edit = await _grnSut.UpdateAsync(grnId, new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-010-REV", null, null, null, "Updated",
            null, create.Data.RowVersion, [new(poLine.Id, "Raw W", "L1", 100m)]), "editor");
        edit.Success.Should().BeTrue(edit.Message);
        edit.Data!.PurchaseOrderStatus.Should().Be("PartiallyReceived");

        var invAfterEdit = await _context.Inventories.AsNoTracking().SingleAsync(x => x.ProductId == raw.Id);
        invAfterEdit.QuantityOnHand.Should().Be(200m);
        invAfterEdit.ReservedQuantity.Should().Be(200m);
        invAfterEdit.AverageCost.Should().Be(150m); // (100*100 + 100*200) / 200

        var claimAfterEdit = await _context.PurchaseOrderClaims.AsNoTracking().SingleAsync(c => c.PurchaseOrderItemId == poLine.Id);
        claimAfterEdit.Status.Should().Be("Active");
        claimAfterEdit.ConvertedToReservationQty.Should().Be(100m);

        // Delete GRN completely
        var del = await _grnSut.DeleteAsync(grnId, new DeleteGoodsReceiptRequest("Wrong DC", edit.Data.RowVersion), "admin");
        del.Success.Should().BeTrue(del.Message);

        var invAfterDel = await _context.Inventories.AsNoTracking().SingleAsync(x => x.ProductId == raw.Id);
        invAfterDel.QuantityOnHand.Should().Be(100m);
        invAfterDel.ReservedQuantity.Should().Be(100m);
        invAfterDel.AverageCost.Should().Be(100m);

        var poAfterDel = await _poSut.GetByIdAsync(po.Id);
        poAfterDel.Data!.Status.Should().Be("Approved");
        poAfterDel.Data.Items.Single().ReceivedQuantity.Should().Be(0m);
        poAfterDel.Data.Items.Single().PendingToReceiveQty.Should().Be(200m);

        // Deleted record stays in DB for history
        var historyRow = await _context.GoodsReceipts.IgnoreQueryFilters().AsNoTracking().SingleAsync(g => g.Id == grnId);
        historyRow.IsDeleted.Should().BeTrue();
        historyRow.DeleteReason.Should().Be("Wrong DC");
        historyRow.DeletedBy.Should().Be("admin");
    }

    [Fact]
    public async Task GRN11_InvoicedOrStockOut_BlocksEditAndDelete()
    {
        var b = await SeedBaseAsync();
        var raw = CreateProduct(b, "1000115", "Resin X", b.RawType, b.KgUnit);
        _context.Products.Add(raw);
        await _context.SaveChangesAsync();

        var po = await CreateApprovedPoAsync(b, b.VendorA, DateTime.UtcNow.Date, (raw, 100m, 100m, null));
        var poLine = po.Items.Single();

        var grnA = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-11A", null, null, null, null,
            null, null, [new(poLine.Id, "Resin X", null, 50m)]), "receiver");
        grnA.Success.Should().BeTrue();

        // Mark invoiced
        var entity = await _context.GoodsReceipts.FirstAsync(x => x.Id == grnA.Data!.Id);
        entity.IsInvoiced = true;
        await _context.SaveChangesAsync();

        var invoicedEdit = await _grnSut.UpdateAsync(grnA.Data!.Id, new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-11A", null, null, null, null,
            null, null, [new(poLine.Id, "Resin X", null, 40m)]), "editor");
        invoicedEdit.Success.Should().BeFalse();
        invoicedEdit.Message.Should().Contain("Purchase Return");

        var invoicedDelete = await _grnSut.DeleteAsync(grnA.Data.Id, new DeleteGoodsReceiptRequest("Test", null), "admin");
        invoicedDelete.Success.Should().BeFalse();
        invoicedDelete.Message.Should().Contain("Purchase Return");

        // Second GRN blocked by subsequent stock-out transaction
        var grnB = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-11B", null, null, null, null,
            null, null, [new(poLine.Id, "Resin X", null, 50m)]), "receiver");
        grnB.Success.Should().BeTrue();

        _context.InventoryTransactions.Add(new InventoryTransaction
        {
            Id = Guid.NewGuid(),
            ProductId = raw.Id,
            WarehouseId = b.Warehouse.Id,
            TransactionType = "ProductionConsumption",
            ReferenceType = "Production",
            Quantity = -10m,
            UnitCost = 100m,
            TransactionDate = DateTime.UtcNow.Date,
            CreatedAt = DateTime.UtcNow.AddSeconds(5),
            CreatedBy = "prod"
        });
        await _context.SaveChangesAsync();

        var usedDelete = await _grnSut.DeleteAsync(grnB.Data!.Id, new DeleteGoodsReceiptRequest("Try delete", null), "admin");
        usedDelete.Success.Should().BeFalse();
        usedDelete.Message.Should().Contain("Purchase Return");
    }

    [Fact]
    public async Task GRN12_ConcurrentReceiving_StaleRowVersionIsRejected()
    {
        var b = await SeedBaseAsync();
        var raw = CreateProduct(b, "1000116", "Pellet", b.RawType, b.KgUnit);
        _context.Products.Add(raw);
        await _context.SaveChangesAsync();

        var po = await CreateApprovedPoAsync(b, b.VendorA, DateTime.UtcNow.Date, (raw, 100m, 100m, null));
        var eligibleBefore = (await _grnSut.GetEligiblePurchaseOrdersAsync(b.VendorA.Id)).Data!.Single();
        var stalePoRowVersion = eligibleBefore.RowVersion;

        // First user receives 60
        var first = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-12A", null, null, null, null,
            stalePoRowVersion, null, [new(po.Items.Single().Id, "Pellet", null, 60m)]), "user1");
        first.Success.Should().BeTrue();

        // Second user tries submitting with the stale RowVersion
        var second = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-12B", null, null, null, null,
            stalePoRowVersion, null, [new(po.Items.Single().Id, "Pellet", null, 40m)]), "user2");
        second.Success.Should().BeFalse();
        second.Message.Should().Contain("changed");
    }

    [Fact]
    public async Task GRN13_NoPricesOrAmountsExposedOnGrnDtosOrPoReceipts()
    {
        var b = await SeedBaseAsync();
        var raw = CreateProduct(b, "1000117", "Powder", b.RawType, b.KgUnit);
        _context.Products.Add(raw);
        await _context.SaveChangesAsync();

        var po = await CreateApprovedPoAsync(b, b.VendorA, DateTime.UtcNow.Date, (raw, 100m, 987.65m, null));
        var grn = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-13", null, null, null, null,
            null, null, [new(po.Items.Single().Id, "Powder", null, 50m)]), "receiver");
        grn.Success.Should().BeTrue();

        var print = await _grnSut.GetForPrintAsync(grn.Data!.Id, "printer");
        print.Success.Should().BeTrue();

        var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var grnJson = JsonSerializer.Serialize(grn.Data, jsonOptions);
        var printJson = JsonSerializer.Serialize(print.Data, jsonOptions);
        var listJson = JsonSerializer.Serialize((await _grnSut.GetAllAsync(1, 20, null, null, null, null)).Data, jsonOptions);
        var poAfter = await _poSut.GetByIdAsync(po.Id);
        var poReceiptsJson = JsonSerializer.Serialize(poAfter.Data!.GoodsReceipts, jsonOptions);

        foreach (var payload in new[] { grnJson, printJson, listJson, poReceiptsJson })
        {
            payload.ToLowerInvariant().Should().NotContain("unitprice");
            payload.ToLowerInvariant().Should().NotContain("lineamount");
            payload.ToLowerInvariant().Should().NotContain("totalamount");
            payload.Should().NotContain("987.65");
        }
    }

    [Fact]
    public async Task GRN14_Decimals_PreservesFifteenDecimalPrecisionWithoutRounding()
    {
        var b = await SeedBaseAsync();
        var raw = CreateProduct(b, "1000118", "Micro Additive", b.RawType, b.PcsUnit);
        _context.Products.Add(raw);
        await _context.SaveChangesAsync();

        const decimal ordered = 1.000000000000000m;
        const decimal received = 0.123456789012345m;
        var po = await CreateApprovedPoAsync(b, b.VendorA, DateTime.UtcNow.Date, (raw, ordered, 100m, null));

        var grn = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-14", null, null, null, null,
            null, null, [new(po.Items.Single().Id, "Micro Additive", null, received)]), "receiver");
        grn.Success.Should().BeTrue();
        grn.Data!.Items.Single().ReceivedQuantity.Should().Be(received);

        var inv = await _context.Inventories.AsNoTracking().SingleAsync(x => x.ProductId == raw.Id);
        inv.QuantityOnHand.Should().Be(received);

        var poAfter = await _poSut.GetByIdAsync(po.Id);
        poAfter.Data!.Items.Single().PendingToReceiveQty.Should().Be(ordered - received);
    }

    [Fact]
    public async Task GRN15_AuditLog_RecordsCreatedUpdatedPrintedAndDeletedWithBeforeAfterValues()
    {
        var b = await SeedBaseAsync();
        var raw = CreateProduct(b, "1000119", "Carton", b.RawType, b.PcsUnit);
        _context.Products.Add(raw);
        await _context.SaveChangesAsync();

        var po = await CreateApprovedPoAsync(b, b.VendorA, DateTime.UtcNow.Date, (raw, 100m, 10m, null));
        var poLineId = po.Items.Single().Id;

        var create = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-15A", null, null, null, null,
            null, null, [new(poLineId, "Carton", null, 40m)]), "alice", "127.0.0.1");
        var grnId = create.Data!.Id;

        var edit = await _grnSut.UpdateAsync(grnId, new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-15B", null, null, null, null,
            null, create.Data.RowVersion, [new(poLineId, "Carton", null, 60m)]), "bob", "127.0.0.2");
        edit.Success.Should().BeTrue(edit.Message);

        var print = await _grnSut.GetForPrintAsync(grnId, "carol", "127.0.0.3");
        print.Success.Should().BeTrue(print.Message);

        var del = await _grnSut.DeleteAsync(grnId, new DeleteGoodsReceiptRequest("Cleanup", null), "dave", "127.0.0.4");
        del.Success.Should().BeTrue(del.Message);

        var logs = await _context.AuditLogs
            .AsNoTracking()
            .Where(l => l.Entity == "GoodsReceipt" && l.EntityId == grnId)
            .OrderBy(l => l.CreatedAt)
            .ToListAsync();

        logs.Select(l => l.Action).Should().ContainInOrder("Created", "Updated", "Printed", "Deleted");
        logs[0].UserId.Should().Be("alice");
        logs[0].NewValues.Should().Contain("DC-15A");
        logs[1].UserId.Should().Be("bob");
        logs[1].OldValues.Should().Contain("DC-15A");
        logs[1].NewValues.Should().Contain("DC-15B");
        logs[2].UserId.Should().Be("carol");
        logs[3].UserId.Should().Be("dave");
        logs[3].OldValues.Should().Contain("DC-15B");
        logs[3].NewValues.Should().Contain("Cleanup");
    }

    [Fact]
    public async Task GRN16_ReservationsAndClaims_PartialKeepsRestClaimedAndOverReceiptKeepsExtraFree()
    {
        var b = await SeedBaseAsync();
        var fin = CreateProduct(b, "2000120", "Bottle M", b.FinType, b.PcsUnit);
        var hdpe = CreateProduct(b, "1000120", "HDPE M", b.RawType, b.KgUnit);
        _context.Products.AddRange(fin, hdpe);
        _context.ItemRecipes.Add(new ItemRecipe
        {
            Id = Guid.NewGuid(), RecipeCode = "RCP-000120", ProductId = fin.Id, Status = "Active", CreatedBy = "test",
            Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = hdpe.Id, Quantity = 1m, Wastage = 0m, SortOrder = 0, CreatedBy = "test" }]
        });
        await _context.SaveChangesAsync();

        var mr = await CreateAndConfirmMrAsync(b, "SO-000120", fin, 100m); // 100 claimed
        var mrItem = mr.Items.Single();
        var po = await CreateApprovedPoAsync(b, b.VendorA, DateTime.UtcNow.Date, (hdpe, 100m, 200m, mrItem.Id));
        var poLineId = po.Items.Single().Id;

        // Partial 60 -> reserves 60, keeps 40 claimed
        var g1 = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-16A", null, null, null, null,
            null, null, [new(poLineId, "HDPE M", null, 60m)]), "receiver");
        g1.Success.Should().BeTrue();

        var inv1 = await _context.Inventories.AsNoTracking().SingleAsync(x => x.ProductId == hdpe.Id);
        inv1.QuantityOnHand.Should().Be(60m);
        inv1.ReservedQuantity.Should().Be(60m);
        (inv1.QuantityOnHand - inv1.ReservedQuantity).Should().Be(0m);

        var claim1 = await _context.PurchaseOrderClaims.AsNoTracking().SingleAsync(c => c.PurchaseOrderItemId == poLineId);
        claim1.Status.Should().Be("Active");
        claim1.ConvertedToReservationQty.Should().Be(60m);

        // Second receipt 70 (total 130 -> 30 over-receipt): reserves remaining 40, leaves 30 free stock
        var g2 = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-16B", null, null, null, null,
            null, null, [new(poLineId, "HDPE M", null, 70m)]), "receiver");
        g2.Success.Should().BeTrue();
        g2.Data!.HasOverReceiptWarning.Should().BeTrue();

        var inv2 = await _context.Inventories.AsNoTracking().SingleAsync(x => x.ProductId == hdpe.Id);
        inv2.QuantityOnHand.Should().Be(130m);
        inv2.ReservedQuantity.Should().Be(100m);
        (inv2.QuantityOnHand - inv2.ReservedQuantity).Should().Be(30m);

        var claim2 = await _context.PurchaseOrderClaims.AsNoTracking().SingleAsync(c => c.PurchaseOrderItemId == poLineId);
        claim2.Status.Should().Be("Fulfilled");
        claim2.ConvertedToReservationQty.Should().Be(100m);
    }

    [Fact]
    public async Task GRN17_ShortClose_ReleasesUnreceivedClaimsAndReturnsQuantityToBom()
    {
        var b = await SeedBaseAsync();
        var fin = CreateProduct(b, "2000121", "Cap S", b.FinType, b.PcsUnit);
        var pp = CreateProduct(b, "1000121", "PP Granules", b.RawType, b.KgUnit);
        _context.Products.AddRange(fin, pp);
        _context.ItemRecipes.Add(new ItemRecipe
        {
            Id = Guid.NewGuid(), RecipeCode = "RCP-000121", ProductId = fin.Id, Status = "Active", CreatedBy = "test",
            Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = pp.Id, Quantity = 1m, Wastage = 0m, SortOrder = 0, CreatedBy = "test" }]
        });
        await _context.SaveChangesAsync();

        var mr = await CreateAndConfirmMrAsync(b, "SO-000121", fin, 1000m);
        var mrItem = mr.Items.Single();
        var po = await CreateApprovedPoAsync(b, b.VendorA, DateTime.UtcNow.Date, (pp, 1000m, 300m, mrItem.Id));
        var poLineId = po.Items.Single().Id;

        // Receive 400 first
        var g1 = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-17", null, null, null, null,
            null, null, [new(poLineId, "PP Granules", null, 400m)]), "receiver");
        g1.Success.Should().BeTrue();

        // BOM currently shows 0 pending since PO-1 ordered 1000
        var bomBefore = (await _poSut.GetBomItemsAsync(mr.Id)).Data!.Single();
        bomBefore.PendingQty.Should().Be(0m);

        // Short-close requires a reason
        var noReason = await _poSut.ShortCloseAsync(po.Id, new ShortClosePurchaseOrderRequest("  "), "manager");
        noReason.Success.Should().BeFalse();

        var sc = await _poSut.ShortCloseAsync(po.Id, new ShortClosePurchaseOrderRequest("Vendor could not supply remaining 600"), "manager");
        sc.Success.Should().BeTrue(sc.Message);
        sc.Data!.Status.Should().Be("Closed");
        sc.Data.IsShortClosed.Should().BeTrue();
        sc.Data.ShortCloseReason.Should().Be("Vendor could not supply remaining 600");

        var claim = await _context.PurchaseOrderClaims.AsNoTracking().SingleAsync(c => c.PurchaseOrderItemId == poLineId);
        claim.Status.Should().Be("Fulfilled");
        claim.ClaimedQuantity.Should().Be(400m);
        claim.ConvertedToReservationQty.Should().Be(400m);

        // Unreceived 600 returns to BOM pending
        var bomAfter = (await _poSut.GetBomItemsAsync(mr.Id)).Data!.Single();
        bomAfter.AlreadyOnPoQty.Should().Be(400m);
        bomAfter.PendingQty.Should().Be(600m);
        bomAfter.IsFullyOrdered.Should().BeFalse();

        // Closed / short-closed PO is excluded from eligible POs for receiving
        var eligible = await _grnSut.GetEligiblePurchaseOrdersAsync(b.VendorA.Id);
        eligible.Data!.Should().NotContain(p => p.Id == po.Id);
    }

    [Fact]
    public async Task GRN18_SplitLots_ValidatesCombinedTotalUpdatesStockAndReversesCleanly()
    {
        var b = await SeedBaseAsync();
        var hips = CreateProduct(b, "1000122", "HIPS 850", b.RawType, b.KgUnit);
        _context.Products.Add(hips);
        await _context.SaveChangesAsync();

        var po = await CreateApprovedPoAsync(b, b.VendorA, DateTime.UtcNow.Date, (hips, 11500m, 400m, null));
        var poLineId = po.Items.Single().Id;

        var grn = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "001213, 001214", null, null, null, "Off grade",
            null, null,
            [
                new(poLineId, "Off grade", "9032802-1H", 6000m),
                new(poLineId, "Off grade", "9032802-1G", 5500m)
            ]), "receiver");

        grn.Success.Should().BeTrue(grn.Message);
        grn.Data!.Items.Should().HaveCount(2);
        grn.Data.UnitTotals.Single().TotalQuantity.Should().Be(11500m);
        grn.Data.HasOverReceiptWarning.Should().BeFalse();
        grn.Data.PurchaseOrderStatus.Should().Be("Closed");

        var inv = await _context.Inventories.AsNoTracking().SingleAsync(x => x.ProductId == hips.Id);
        inv.QuantityOnHand.Should().Be(11500m);

        // Delete reverses both split lot rows cleanly
        var del = await _grnSut.DeleteAsync(grn.Data.Id, new DeleteGoodsReceiptRequest("Re-entry", grn.Data.RowVersion), "admin");
        del.Success.Should().BeTrue();

        var invAfter = await _context.Inventories.AsNoTracking().SingleAsync(x => x.ProductId == hips.Id);
        invAfter.QuantityOnHand.Should().Be(0m);
        var poAfter = await _poSut.GetByIdAsync(po.Id);
        poAfter.Data!.Status.Should().Be("Approved");
        poAfter.Data.Items.Single().PendingToReceiveQty.Should().Be(11500m);
    }

    [Fact]
    public async Task GRN20_EditClaimedGrn_ReactivatesReleasedStockReservationWithUpdatedQty()
    {
        var b = await SeedBaseAsync();
        var fin = CreateProduct(b, "2000125", "Cap U", b.FinType, b.PcsUnit);
        var pp = CreateProduct(b, "1000125", "PP Grade U", b.RawType, b.KgUnit);
        _context.Products.AddRange(fin, pp);
        _context.ItemRecipes.Add(new ItemRecipe
        {
            Id = Guid.NewGuid(), RecipeCode = "RCP-000125", ProductId = fin.Id, Status = "Active", CreatedBy = "test",
            Items = [new ItemRecipeItem { Id = Guid.NewGuid(), ItemId = pp.Id, Quantity = 1m, Wastage = 0m, SortOrder = 0, CreatedBy = "test" }]
        });
        await _context.SaveChangesAsync();

        var mr = await CreateAndConfirmMrAsync(b, "SO-000125", fin, 500m);
        var mrItem = mr.Items.Single();
        var po = await CreateApprovedPoAsync(b, b.VendorA, DateTime.UtcNow.Date, (pp, 500m, 200m, mrItem.Id));
        var poLineId = po.Items.Single().Id;

        var create = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-20", null, null, null, null,
            null, null, [new(poLineId, "PP Grade U", null, 300m)]), "receiver");
        create.Success.Should().BeTrue(create.Message);

        var update = await _grnSut.UpdateAsync(create.Data!.Id, new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-20", null, null, null, "Adjusted",
            create.Data.RowVersion, null, [new(poLineId, "PP Grade U", null, 450m)]), "editor");
        update.Success.Should().BeTrue(update.Message);

        var res = await _context.StockReservations.AsNoTracking()
            .SingleAsync(r => r.ReferenceId == mr.Id && r.ProductId == pp.Id);
        res.Status.Should().Be("Active");
        res.ReleasedAt.Should().BeNull();
        res.ReleasedBy.Should().BeNull();
        res.ReservedQuantity.Should().Be(450m);

        var inv = await _context.Inventories.AsNoTracking().SingleAsync(x => x.ProductId == pp.Id);
        inv.QuantityOnHand.Should().Be(450m);
        inv.ReservedQuantity.Should().Be(450m);
    }

    [Fact]
    public async Task GRN21_ShortClosedPo_BlocksGrnEditAndDeleteAndReportsCannotModify()
    {
        var b = await SeedBaseAsync();
        var pp = CreateProduct(b, "1000126", "PP Grade V", b.RawType, b.KgUnit);
        _context.Products.Add(pp);
        await _context.SaveChangesAsync();

        var po = await CreateApprovedPoAsync(b, b.VendorA, DateTime.UtcNow.Date, (pp, 500m, 200m, null));
        var poLineId = po.Items.Single().Id;

        var grn = await _grnSut.CreateAsync(new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-21", null, null, null, null,
            null, null, [new(poLineId, "PP Grade V", null, 200m)]), "receiver");
        grn.Success.Should().BeTrue();

        var sc = await _poSut.ShortCloseAsync(po.Id, new ShortClosePurchaseOrderRequest("Discontinued"), "manager");
        sc.Success.Should().BeTrue();

        var fetched = await _grnSut.GetByIdAsync(grn.Data!.Id);
        fetched.Success.Should().BeTrue();
        fetched.Data!.CanModify.Should().BeFalse();
        fetched.Data.ModifyBlockedReason.Should().Contain("short-closed");

        var edit = await _grnSut.UpdateAsync(grn.Data.Id, new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, po.Id, b.VendorA.Id, null, "DC-21", null, null, null, null,
            fetched.Data.RowVersion, null, [new(poLineId, "PP Grade V", null, 250m)]), "editor");
        edit.Success.Should().BeFalse();

        var del = await _grnSut.DeleteAsync(grn.Data.Id, new DeleteGoodsReceiptRequest("Test", fetched.Data.RowVersion), "admin");
        del.Success.Should().BeFalse();

        var inv = await _context.Inventories.AsNoTracking().SingleAsync(x => x.ProductId == pp.Id);
        inv.QuantityOnHand.Should().Be(200m);
    }
}
