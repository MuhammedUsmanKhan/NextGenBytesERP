using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using NextGenBytes.ERP.Application.Common.Interfaces;
using NextGenBytes.ERP.Application.SalesOrders.DTOs;
using NextGenBytes.ERP.Domain.Definitions;
using NextGenBytes.ERP.Domain.Products;
using NextGenBytes.ERP.Infrastructure.Persistence;
using NextGenBytes.ERP.Infrastructure.SalesOrders.Services;

namespace NextGenBytes.ERP.UnitTests.Services;

public sealed class SalesOrderServiceTests
{
    private readonly AppDbContext _context;
    private readonly Mock<ISequenceService> _sequenceServiceMock;
    private readonly SalesOrderService _sut;

    public SalesOrderServiceTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new AppDbContext(options);
        _sequenceServiceMock = new Mock<ISequenceService>();
        _sequenceServiceMock
            .Setup(s => s.GetNextSequenceAsync("SalesOrder", "DEFAULT", It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        _sut = new SalesOrderService(_context, _sequenceServiceMock.Object);
    }

    private async Task<(Customer customer, Product product, Department deptA, Department deptB, Department deptC)> SeedBaseAsync()
    {
        var customer = new Customer
        {
            Id = Guid.NewGuid(),
            CustomerCode = "10-01-03-000001",
            CompanyName = "Acme Corp",
            Status = "Active",
            CreatedBy = "test"
        };

        var unit = new Unit
        {
            Id = Guid.NewGuid(),
            Code = "UNIT-000001",
            Name = "Piece",
            ShortName = "PCS",
            Status = "Active",
            CreatedBy = "test"
        };

        var productType = new ProductType
        {
            Id = Guid.NewGuid(),
            Code = "FIN",
            Name = "Finished Goods",
            Status = "Active",
            CreatedBy = "test"
        };

        var product = new Product
        {
            Id = Guid.NewGuid(),
            ProductCode = "PROD-000001",
            Name = "Widget A",
            ProductTypeId = productType.Id,
            UnitId = unit.Id,
            Status = "Active",
            CreatedBy = "test"
        };

        var deptA = new Department { Id = Guid.NewGuid(), Code = "DEPT-000001", Name = "Cutting", Status = "Active", CreatedBy = "test" };
        var deptB = new Department { Id = Guid.NewGuid(), Code = "DEPT-000002", Name = "Stitching", Status = "Active", CreatedBy = "test" };
        var deptC = new Department { Id = Guid.NewGuid(), Code = "DEPT-000003", Name = "Packing", Status = "Active", CreatedBy = "test" };

        _context.Customers.Add(customer);
        _context.ProductTypes.Add(productType);
        _context.Units.Add(unit);
        _context.Products.Add(product);
        _context.Departments.AddRange(deptA, deptB, deptC);
        await _context.SaveChangesAsync();

        return (customer, product, deptA, deptB, deptC);
    }

    [Fact]
    public async Task CreateAsync_WithMultipleDepartments_PersistsAllDepartments()
    {
        var (customer, product, deptA, deptB, _) = await SeedBaseAsync();

        var request = new CreateSalesOrderRequest(
            OrderDate: DateTime.UtcNow.Date,
            CustomerId: customer.Id,
            CustomerPurchaseOrderNumber: "PO-101",
            ExpectedDeliveryDate: null,
            WarehouseId: null,
            DepartmentId: null,
            CycleShot: null,
            Remarks: null,
            DiscountAmount: 0,
            TaxAmount: 0,
            Items: [new CreateSalesOrderItemRequest(product.Id, "Line 1", 5, 100)],
            DepartmentIds: [deptA.Id, deptB.Id]);

        var result = await _sut.CreateAsync(request, "tester");

        result.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.DepartmentIds.Should().BeEquivalentTo([deptA.Id, deptB.Id]);
        result.Data.DepartmentNames.Should().BeEquivalentTo(["Cutting", "Stitching"]);
        result.Data.DepartmentId.Should().Be(deptA.Id);
    }

    [Fact]
    public async Task UpdateAsync_ReplacesDepartments_Successfully()
    {
        var (customer, product, deptA, deptB, deptC) = await SeedBaseAsync();

        var created = await _sut.CreateAsync(new CreateSalesOrderRequest(
            OrderDate: DateTime.UtcNow.Date,
            CustomerId: customer.Id,
            CustomerPurchaseOrderNumber: null,
            ExpectedDeliveryDate: null,
            WarehouseId: null,
            DepartmentId: null,
            CycleShot: null,
            Remarks: null,
            DiscountAmount: 0,
            TaxAmount: 0,
            Items: [new CreateSalesOrderItemRequest(product.Id, null, 2, 50)],
            DepartmentIds: [deptA.Id, deptB.Id]), "tester");

        created.Success.Should().BeTrue();

        var updated = await _sut.UpdateAsync(created.Data!.Id, new UpdateSalesOrderRequest(
            OrderDate: DateTime.UtcNow.Date,
            CustomerId: customer.Id,
            CustomerPurchaseOrderNumber: null,
            ExpectedDeliveryDate: null,
            WarehouseId: null,
            DepartmentId: null,
            CycleShot: null,
            Remarks: null,
            DiscountAmount: 0,
            TaxAmount: 0,
            Items: [new UpdateSalesOrderItemRequest(null, product.Id, null, 3, 50)],
            DepartmentIds: [deptB.Id, deptC.Id]), "tester");

        updated.Success.Should().BeTrue();
        updated.Data!.DepartmentIds.Should().BeEquivalentTo([deptB.Id, deptC.Id]);
        updated.Data.DepartmentNames.Should().BeEquivalentTo(["Stitching", "Packing"]);
    }

    [Fact]
    public async Task CreateAsync_WithSingleDepartmentIdOnly_MapsToDepartmentIds()
    {
        var (customer, product, deptA, _, _) = await SeedBaseAsync();

        var result = await _sut.CreateAsync(new CreateSalesOrderRequest(
            OrderDate: DateTime.UtcNow.Date,
            CustomerId: customer.Id,
            CustomerPurchaseOrderNumber: null,
            ExpectedDeliveryDate: null,
            WarehouseId: null,
            DepartmentId: deptA.Id,
            CycleShot: null,
            Remarks: null,
            DiscountAmount: 0,
            TaxAmount: 0,
            Items: [new CreateSalesOrderItemRequest(product.Id, null, 1, 25)]), "tester");

        result.Success.Should().BeTrue();
        result.Data!.DepartmentIds.Should().ContainSingle().Which.Should().Be(deptA.Id);
        result.Data.DepartmentNames.Should().ContainSingle().Which.Should().Be("Cutting");
    }

    [Fact]
    public async Task CreateAsync_WithUnknownDepartment_ReturnsFailure()
    {
        var (customer, product, _, _, _) = await SeedBaseAsync();

        var result = await _sut.CreateAsync(new CreateSalesOrderRequest(
            OrderDate: DateTime.UtcNow.Date,
            CustomerId: customer.Id,
            CustomerPurchaseOrderNumber: null,
            ExpectedDeliveryDate: null,
            WarehouseId: null,
            DepartmentId: null,
            CycleShot: null,
            Remarks: null,
            DiscountAmount: 0,
            TaxAmount: 0,
            Items: [new CreateSalesOrderItemRequest(product.Id, null, 1, 25)],
            DepartmentIds: [Guid.NewGuid()]), "tester");

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Department with ID");
    }
}
