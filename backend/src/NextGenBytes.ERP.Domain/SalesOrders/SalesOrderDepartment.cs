using NextGenBytes.ERP.Domain.Definitions;

namespace NextGenBytes.ERP.Domain.SalesOrders;

public sealed class SalesOrderDepartment
{
    public Guid SalesOrderId { get; set; }
    public SalesOrder SalesOrder { get; set; } = null!;

    public Guid DepartmentId { get; set; }
    public Department Department { get; set; } = null!;
}
