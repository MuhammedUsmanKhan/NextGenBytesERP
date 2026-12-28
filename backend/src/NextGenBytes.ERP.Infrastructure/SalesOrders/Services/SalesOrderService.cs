using Microsoft.EntityFrameworkCore;
using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Common.Interfaces;
using NextGenBytes.ERP.Application.SalesOrders.DTOs;
using NextGenBytes.ERP.Application.SalesOrders.Interfaces;
using NextGenBytes.ERP.Domain.SalesOrders;
using NextGenBytes.ERP.Infrastructure.Persistence;

namespace NextGenBytes.ERP.Infrastructure.SalesOrders.Services;

public sealed class SalesOrderService : ISalesOrderService
{
    private const string CodePrefix = "SO-";

    private readonly AppDbContext _context;
    private readonly ISequenceService _sequenceService;

    public SalesOrderService(AppDbContext context, ISequenceService sequenceService)
    {
        _context = context;
        _sequenceService = sequenceService;
    }

    public async Task<ApiResponse<PagedResponse<SalesOrderResponse>>> GetAllAsync(
        int page, int pageSize, string? search, string? status)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        IQueryable<SalesOrder> query = _context.SalesOrders
            .AsNoTracking()
            .Include(x => x.Customer)
            .Include(x => x.Warehouse)
            .Include(x => x.Department)
            .Include(x => x.SalesOrderDepartments)
                .ThenInclude(x => x.Department);

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(x =>
                x.SalesOrderNumber.Contains(search) ||
                x.Customer.CompanyName.Contains(search));

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.Status == status);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(x => x.OrderDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => x.ToResponse())
            .ToListAsync();

        return ApiResponse<PagedResponse<SalesOrderResponse>>.Ok(
            new PagedResponse<SalesOrderResponse>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            });
    }

    public async Task<ApiResponse<SalesOrderResponse>> GetByIdAsync(Guid id)
    {
        var entity = await _context.SalesOrders
            .AsNoTracking()
            .Include(x => x.Customer)
            .Include(x => x.Warehouse)
            .Include(x => x.Department)
            .Include(x => x.SalesOrderDepartments)
                .ThenInclude(x => x.Department)
            .Include(x => x.Items)
                .ThenInclude(x => x.Product)
                    .ThenInclude(p => p.Unit)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (entity is null)
            return ApiResponse<SalesOrderResponse>.Fail($"Sales Order with ID '{id}' not found.");

        return ApiResponse<SalesOrderResponse>.Ok(entity.ToResponse());
    }

    public async Task<ApiResponse<SalesOrderResponse>> CreateAsync(
        CreateSalesOrderRequest request, string createdBy)
    {
        if (request.Items is null || request.Items.Count == 0)
            return ApiResponse<SalesOrderResponse>.Fail("At least one item is required.");

        if (request.DiscountAmount < 0 || request.TaxAmount < 0)
            return ApiResponse<SalesOrderResponse>.Fail("Discount amount and tax amount cannot be negative.");

        await using var tx = await _context.Database.BeginTransactionAsync();

        try
        {
            var customer = await _context.Customers
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == request.CustomerId && !x.IsDeleted);

            if (customer is null)
            {
                await tx.RollbackAsync();
                return ApiResponse<SalesOrderResponse>.Fail($"Customer with ID '{request.CustomerId}' not found.");
            }

            if (request.WarehouseId.HasValue)
            {
                var warehouse = await _context.Warehouses
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.Id == request.WarehouseId.Value && !x.IsDeleted);

                if (warehouse is null)
                {
                    await tx.RollbackAsync();
                    return ApiResponse<SalesOrderResponse>.Fail($"Warehouse with ID '{request.WarehouseId}' not found.");
                }
            }

            var departmentIds = ResolveDepartmentIds(request.DepartmentId, request.DepartmentIds);
            var deptError = await ValidateDepartmentsAsync(departmentIds);
            if (deptError is not null)
            {
                await tx.RollbackAsync();
                return ApiResponse<SalesOrderResponse>.Fail(deptError);
            }

            var (itemError, _) = await ValidateOrderItemsAsync(
                request.Items.Select(i => (i.ProductId, i.Quantity, i.UnitPrice)));
            if (itemError is not null)
            {
                await tx.RollbackAsync();
                return ApiResponse<SalesOrderResponse>.Fail(itemError);
            }

            var nextNumber = await _sequenceService.GetNextSequenceAsync("SalesOrder", "DEFAULT");
            var salesOrderNumber = $"{CodePrefix}{nextNumber:D6}";

            var salesOrder = new SalesOrder
            {
                Id = Guid.NewGuid(),
                SalesOrderNumber = salesOrderNumber,
                OrderDate = request.OrderDate,
                CustomerId = request.CustomerId,
                Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim(),
                CustomerPurchaseOrderNumber = request.CustomerPurchaseOrderNumber,
                ExpectedDeliveryDate = request.ExpectedDeliveryDate,
                WarehouseId = request.WarehouseId,
                DepartmentId = departmentIds.Count > 0 ? departmentIds[0] : null,
                CycleShot = request.CycleShot,
                Status = "Open",
                Remarks = request.Remarks,
                DiscountAmount = request.DiscountAmount,
                TaxAmount = request.TaxAmount,
                CreatedBy = createdBy
            };

            decimal subTotal = 0;

            foreach (var item in request.Items)
            {
                var lineAmount = item.Quantity * item.UnitPrice;
                subTotal += lineAmount;

                salesOrder.Items.Add(new SalesOrderItem
                {
                    Id = Guid.NewGuid(),
                    SalesOrderId = salesOrder.Id,
                    ProductId = item.ProductId,
                    Description = item.Description,
                    Quantity = item.Quantity,
                    UnitPrice = item.UnitPrice,
                    LineAmount = lineAmount,
                    CreatedBy = createdBy
                });
            }

            if (salesOrder.DiscountAmount > subTotal)
            {
                await tx.RollbackAsync();
                return ApiResponse<SalesOrderResponse>.Fail("Discount amount cannot exceed order subtotal.");
            }

            salesOrder.SubTotal = subTotal;
            salesOrder.GrandTotal = subTotal - salesOrder.DiscountAmount + salesOrder.TaxAmount;

            foreach (var departmentId in departmentIds)
            {
                salesOrder.SalesOrderDepartments.Add(new SalesOrderDepartment
                {
                    SalesOrderId = salesOrder.Id,
                    DepartmentId = departmentId
                });
            }

            _context.SalesOrders.Add(salesOrder);
            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            var saved = await _context.SalesOrders
                .AsNoTracking()
                .Include(x => x.Customer)
                .Include(x => x.Warehouse)
                .Include(x => x.Department)
                .Include(x => x.SalesOrderDepartments)
                    .ThenInclude(x => x.Department)
                .Include(x => x.Items)
                    .ThenInclude(x => x.Product)
                        .ThenInclude(p => p.Unit)
                .FirstAsync(x => x.Id == salesOrder.Id);

            return ApiResponse<SalesOrderResponse>.Ok(
                saved.ToResponse(), $"Sales Order created successfully. Number: {salesOrderNumber}");
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<ApiResponse<SalesOrderResponse>> UpdateAsync(
        Guid id, UpdateSalesOrderRequest request, string updatedBy)
    {
        if (request.Items is null || request.Items.Count == 0)
            return ApiResponse<SalesOrderResponse>.Fail("At least one item is required.");

        if (request.DiscountAmount < 0 || request.TaxAmount < 0)
            return ApiResponse<SalesOrderResponse>.Fail("Discount amount and tax amount cannot be negative.");

        var entity = await _context.SalesOrders
            .Include(x => x.Items)
            .Include(x => x.SalesOrderDepartments)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (entity is null)
            return ApiResponse<SalesOrderResponse>.Fail($"Sales Order with ID '{id}' not found.");

        if (entity.Status != "Open")
            return ApiResponse<SalesOrderResponse>.Fail("Only Open sales orders can be updated.");

        var customer = await _context.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.CustomerId && !x.IsDeleted);

        if (customer is null)
            return ApiResponse<SalesOrderResponse>.Fail($"Customer with ID '{request.CustomerId}' not found.");

        if (request.WarehouseId.HasValue)
        {
            var warehouse = await _context.Warehouses
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == request.WarehouseId.Value && !x.IsDeleted);

            if (warehouse is null)
                return ApiResponse<SalesOrderResponse>.Fail($"Warehouse with ID '{request.WarehouseId}' not found.");
        }

        var departmentIds = ResolveDepartmentIds(request.DepartmentId, request.DepartmentIds);
        var deptError = await ValidateDepartmentsAsync(departmentIds);
        if (deptError is not null)
            return ApiResponse<SalesOrderResponse>.Fail(deptError);

        var (itemError, expectedSubTotal) = await ValidateOrderItemsAsync(
            request.Items.Select(i => (i.ProductId, i.Quantity, i.UnitPrice)));
        if (itemError is not null)
            return ApiResponse<SalesOrderResponse>.Fail(itemError);

        if (request.DiscountAmount > expectedSubTotal)
            return ApiResponse<SalesOrderResponse>.Fail("Discount amount cannot exceed order subtotal.");

        entity.OrderDate = request.OrderDate;
        entity.CustomerId = request.CustomerId;
        entity.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        entity.CustomerPurchaseOrderNumber = request.CustomerPurchaseOrderNumber;
        entity.ExpectedDeliveryDate = request.ExpectedDeliveryDate;
        entity.WarehouseId = request.WarehouseId;
        entity.DepartmentId = departmentIds.Count > 0 ? departmentIds[0] : null;
        entity.CycleShot = request.CycleShot;
        entity.Remarks = request.Remarks;
        entity.DiscountAmount = request.DiscountAmount;
        entity.TaxAmount = request.TaxAmount;
        entity.UpdatedAt = DateTime.UtcNow;
        entity.UpdatedBy = updatedBy;

        foreach (var existingDept in entity.SalesOrderDepartments.ToList())
        {
            _context.Entry(existingDept).State = EntityState.Deleted;
        }

        foreach (var departmentId in departmentIds)
        {
            _context.SalesOrderDepartments.Add(new SalesOrderDepartment
            {
                SalesOrderId = entity.Id,
                DepartmentId = departmentId
            });
        }

        foreach (var item in entity.Items.ToList())
        {
            _context.Entry(item).State = EntityState.Deleted;
        }

        decimal subTotal = 0;

        foreach (var item in request.Items)
        {
            var lineAmount = item.Quantity * item.UnitPrice;
            subTotal += lineAmount;

            _context.SalesOrderItems.Add(new SalesOrderItem
            {
                Id = Guid.NewGuid(),
                SalesOrderId = entity.Id,
                ProductId = item.ProductId,
                Description = item.Description,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                LineAmount = lineAmount,
                CreatedBy = updatedBy
            });
        }

        entity.SubTotal = subTotal;
        entity.GrandTotal = subTotal - entity.DiscountAmount + entity.TaxAmount;

        await _context.SaveChangesAsync();

        var saved = await _context.SalesOrders
            .AsNoTracking()
            .Include(x => x.Customer)
            .Include(x => x.Warehouse)
            .Include(x => x.Department)
            .Include(x => x.SalesOrderDepartments)
                .ThenInclude(x => x.Department)
            .Include(x => x.Items)
                .ThenInclude(x => x.Product)
                    .ThenInclude(p => p.Unit)
            .FirstAsync(x => x.Id == entity.Id);

        return ApiResponse<SalesOrderResponse>.Ok(saved.ToResponse(), "Sales Order updated successfully.");
    }

    public async Task<ApiResponse<SalesOrderResponse>> CloseAsync(Guid id, string updatedBy)
    {
        var entity = await _context.SalesOrders
            .Include(x => x.Items)
            .Include(x => x.SalesOrderDepartments)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (entity is null)
            return ApiResponse<SalesOrderResponse>.Fail($"Sales Order with ID '{id}' not found.");

        if (entity.Status != "Open")
            return ApiResponse<SalesOrderResponse>.Fail("Only Open sales orders can be closed.");

        entity.Status = "Closed";
        entity.UpdatedAt = DateTime.UtcNow;
        entity.UpdatedBy = updatedBy;

        await _context.SaveChangesAsync();

        var saved = await _context.SalesOrders
            .AsNoTracking()
            .Include(x => x.Customer)
            .Include(x => x.Warehouse)
            .Include(x => x.Department)
            .Include(x => x.SalesOrderDepartments)
                .ThenInclude(x => x.Department)
            .Include(x => x.Items)
                .ThenInclude(x => x.Product)
                    .ThenInclude(p => p.Unit)
            .FirstAsync(x => x.Id == entity.Id);

        return ApiResponse<SalesOrderResponse>.Ok(saved.ToResponse(), "Sales Order closed successfully.");
    }

    public async Task<ApiResponse<bool>> DeleteAsync(Guid id, string deletedBy)
    {
        var entity = await _context.SalesOrders.FirstOrDefaultAsync(x => x.Id == id);

        if (entity is null)
            return ApiResponse<bool>.Fail($"Sales Order with ID '{id}' not found.");

        if (entity.Status != "Open")
            return ApiResponse<bool>.Fail("Only Open sales orders can be deleted.");

        entity.IsDeleted = true;
        entity.DeletedAt = DateTime.UtcNow;
        entity.UpdatedAt = DateTime.UtcNow;
        entity.UpdatedBy = deletedBy;

        await _context.SaveChangesAsync();

        return ApiResponse<bool>.Ok(true, "Sales Order deleted successfully.");
    }

    private static List<Guid> ResolveDepartmentIds(Guid? singleDepartmentId, List<Guid>? departmentIds)
    {
        if (departmentIds is { Count: > 0 })
            return departmentIds.Where(id => id != Guid.Empty).Distinct().ToList();

        return singleDepartmentId.HasValue && singleDepartmentId.Value != Guid.Empty
            ? [singleDepartmentId.Value]
            : [];
    }

    private async Task<string?> ValidateDepartmentsAsync(List<Guid> departmentIds)
    {
        if (departmentIds.Count == 0)
            return null;

        var foundIds = await _context.Departments
            .AsNoTracking()
            .Where(x => departmentIds.Contains(x.Id) && !x.IsDeleted)
            .Select(x => x.Id)
            .ToListAsync();

        var missingId = departmentIds.FirstOrDefault(id => !foundIds.Contains(id));
        return missingId != Guid.Empty
            ? $"Department with ID '{missingId}' not found."
            : null;
    }

    private async Task<(string? Error, decimal SubTotal)> ValidateOrderItemsAsync(
        IEnumerable<(Guid ProductId, decimal Quantity, decimal UnitPrice)> items)
    {
        var itemList = items.ToList();
        var productIds = itemList.Select(i => i.ProductId).Distinct().ToList();
        var productMap = await _context.Products
            .AsNoTracking()
            .Include(x => x.ProductType)
            .Where(x => productIds.Contains(x.Id) && !x.IsDeleted)
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.Status,
                TypeCode = x.ProductType != null ? x.ProductType.Code : null,
                TypeName = x.ProductType != null ? x.ProductType.Name : null,
            })
            .ToDictionaryAsync(x => x.Id);

        decimal subTotal = 0;
        foreach (var item in itemList)
        {
            if (!productMap.TryGetValue(item.ProductId, out var product))
                return ($"Product with ID '{item.ProductId}' not found.", 0);

            if (product.Status != "Active")
                return ($"Product '{product.Name}' is inactive and cannot be added to a sales order.", 0);

            var code = product.TypeCode?.Trim().ToUpperInvariant();
            var name = product.TypeName?.Trim().ToUpperInvariant() ?? string.Empty;
            var isSellable = code is "FIN" or "SEMI"
                || name.Contains("FINISHED GOODS")
                || name.Contains("SEMI FINISHED")
                || name.Contains("SEMI-FINISHED");

            if (!isSellable)
                return ($"Product '{product.Name}' is not a Finished Goods or Semi Finished product.", 0);

            if (item.Quantity <= 0)
                return ($"Quantity must be greater than 0 for product '{product.Name}'.", 0);

            if (item.UnitPrice < 0)
                return ($"Unit price cannot be negative for product '{product.Name}'.", 0);

            subTotal += item.Quantity * item.UnitPrice;
        }

        return (null, subTotal);
    }
}
