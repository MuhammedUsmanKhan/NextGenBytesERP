using NextGenBytes.ERP.Domain.Definitions;
using NextGenBytes.ERP.Domain.SalesOrders;

namespace NextGenBytes.ERP.Domain.Production;

public sealed class MaterialRequirement
{
    public Guid Id { get; set; }
    public string RequirementNumber { get; set; } = string.Empty;
    public DateTime RequirementDate { get; set; }
    public string? Reference { get; set; }
    public string Status { get; set; } = "Draft";

    public Guid SalesOrderId { get; set; }
    public SalesOrder SalesOrder { get; set; } = null!;

    public Guid WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;

    public bool UseFinishedStock { get; set; } = true;
    public bool UseSemiFinishedStock { get; set; } = true;
    public bool UseMaterialStock { get; set; } = true;
    public bool CountOpenPOs { get; set; } = true;

    public byte[] RowVersion { get; set; } = [];

    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }

    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    public ICollection<MaterialRequirementItem> Items { get; set; } = [];
    public ICollection<MaterialRequirementBreakdownNode> BreakdownNodes { get; set; } = [];
}
