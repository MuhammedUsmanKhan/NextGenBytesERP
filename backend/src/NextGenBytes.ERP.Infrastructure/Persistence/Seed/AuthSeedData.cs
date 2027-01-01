using Microsoft.EntityFrameworkCore;
using NextGenBytes.ERP.Domain.Authentication;
using NextGenBytes.ERP.Infrastructure.Identity;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Seed;

public static class AuthSeedData
{
    public static readonly Guid AdminRoleId = Guid.Parse("C1A2B3C4-D5E6-7890-ABCD-EF1234567890");
    public static readonly Guid EditorRoleId = Guid.Parse("D2B3C4D5-E6F7-8901-BCDE-F12345678901");
    public static readonly Guid ViewerRoleId = Guid.Parse("E3C4D5E6-F7A8-9012-CDEF-123456789012");

    public static readonly Guid PermOrdersView = Guid.Parse("A1B2C3D4-E5F6-7890-ABCD-EF1234567890");
    public static readonly Guid PermOrdersEdit = Guid.Parse("B2C3D4E5-F6A7-8901-BCDE-F12345678901");
    public static readonly Guid PermOrdersDelete = Guid.Parse("C3D4E5F6-A7B8-9012-CDEF-123456789012");
    public static readonly Guid PermUsersView = Guid.Parse("D4E5F6A7-B8C9-0123-DE01-234567890123");
    public static readonly Guid PermUsersEdit = Guid.Parse("E5F6A7B8-C9D0-1234-EF12-345678901234");
    public static readonly Guid PermUsersDelete = Guid.Parse("F6A7B8C9-D0E1-2345-FA23-456789012345");
    public static readonly Guid PermRolesManage = Guid.Parse("D0E1F2A3-B4C5-6789-DE56-789012345678");
    public static readonly Guid PermDefinitionsView = Guid.Parse("E1F2A3B4-C5D6-7890-EF12-345678901234");
    public static readonly Guid PermDefinitionsEdit = Guid.Parse("F2A3B4C5-D6E7-8901-F123-456789012345");
    public static readonly Guid PermVendorView = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000001");
    public static readonly Guid PermVendorCreate = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000002");
    public static readonly Guid PermVendorUpdate = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000003");
    public static readonly Guid PermVendorDelete = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000004");
    public static readonly Guid PermCustomerView = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000005");
    public static readonly Guid PermCustomerCreate = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000006");
    public static readonly Guid PermCustomerUpdate = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000007");
    public static readonly Guid PermCustomerDelete = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000008");
    public static readonly Guid PermAttendanceOverride = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000009");
    public static readonly Guid PermOvertimePolicyView = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000010");
    public static readonly Guid PermOvertimePolicyManage = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000011");
    public static readonly Guid PermOvertimeRequestView = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000012");
    public static readonly Guid PermOvertimeRequestApprove = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000013");
    public static readonly Guid PermOvertimeAdjustmentManage = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000014");
    public static readonly Guid PermPayrollView = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000015");
    public static readonly Guid PermPayrollManage = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000016");
    public static readonly Guid PermPayrollApprove = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000017");
    public static readonly Guid PermPayrollOverride = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000018");
    public static readonly Guid PermBiometricManage = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000019");
    public static readonly Guid PermAuditLogsView = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000020");
    public static readonly Guid PermInventoryView = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000021");
    public static readonly Guid PermInventoryManage = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000022");
    public static readonly Guid PermProductsView = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000023");
    public static readonly Guid PermProductsManage = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000024");
    public static readonly Guid PermProductionView = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000025");
    public static readonly Guid PermProductionManage = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000026");
    public static readonly Guid PermPurchasesView = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000027");
    public static readonly Guid PermPurchasesManage = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000028");
    public static readonly Guid PermPurchasesApprove = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000029");
    public static readonly Guid PermPurchasesReceive = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000030");
    public static readonly Guid PermGoodsReceiptsView = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000031");
    public static readonly Guid PermGoodsReceiptsCreate = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000032");
    public static readonly Guid PermGoodsReceiptsEdit = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000033");
    public static readonly Guid PermGoodsReceiptsDelete = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000034");
    public static readonly Guid PermGoodsReceiptsPrint = Guid.Parse("A1B2C3D4-E5F6-7890-0000-000000000035");

    public static IEnumerable<Permission> DefaultPermissions =>
    [
        new(PermOrdersView, "Orders.View", "View orders"),
        new(PermOrdersEdit, "Orders.Edit", "Edit orders"),
        new(PermOrdersDelete, "Orders.Delete", "Delete orders"),
        new(PermUsersView, "Users.View", "View users"),
        new(PermUsersEdit, "Users.Edit", "Edit users"),
        new(PermUsersDelete, "Users.Delete", "Delete users"),
        new(PermRolesManage, "Roles.Manage", "Manage roles and permissions"),
        new(PermDefinitionsView, "Definitions.View", "View definitions"),
        new(PermDefinitionsEdit, "Definitions.Edit", "Edit definitions"),
        new(PermVendorView, "Vendor.View", "View vendors"),
        new(PermVendorCreate, "Vendor.Create", "Create vendors"),
        new(PermVendorUpdate, "Vendor.Update", "Update vendors"),
        new(PermVendorDelete, "Vendor.Delete", "Delete vendors"),
        new(PermCustomerView, "Customer.View", "View customers"),
        new(PermCustomerCreate, "Customer.Create", "Create customers"),
        new(PermCustomerUpdate, "Customer.Update", "Update customers"),
        new(PermCustomerDelete, "Customer.Delete", "Delete customers"),
        new(PermAttendanceOverride, "Attendance.Override", "Override and manually correct attendance records"),
        new(PermOvertimePolicyView, "OvertimePolicy.View", "View overtime policies and assignments"),
        new(PermOvertimePolicyManage, "OvertimePolicy.Manage", "Create, edit and assign overtime policies"),
        new(PermOvertimeRequestView, "OvertimeRequest.View", "View overtime requests and queues"),
        new(PermOvertimeRequestApprove, "OvertimeRequest.Approve", "Approve or reject overtime requests"),
        new(PermOvertimeAdjustmentManage, "OvertimeAdjustment.Manage", "Create and approve monthly overtime adjustments"),
        new(PermPayrollView, "Payroll.View", "View employees, attendance, loans, and payroll runs"),
        new(PermPayrollManage, "Payroll.Manage", "Create, edit, and calculate employees, shifts, loans, and draft payroll"),
        new(PermPayrollApprove, "Payroll.Approve", "Approve and lock payroll runs"),
        new(PermPayrollOverride, "Payroll.Override", "Approve payroll runs with unresolved attendance or overtime overrides"),
        new(PermBiometricManage, "Biometric.Manage", "Manage biometric devices, sync logs, holidays, and attendance rules"),
        new(PermAuditLogsView, "AuditLogs.View", "View audit trail logs"),
        new(PermInventoryView, "Inventory.View", "View inventory balances and transactions"),
        new(PermInventoryManage, "Inventory.Manage", "Create opening stock and manage inventory"),
        new(PermProductsView, "Products.View", "View products"),
        new(PermProductsManage, "Products.Manage", "Create, edit, and delete products"),
        new(PermProductionView, "Production.View", "View production item recipes"),
        new(PermProductionManage, "Production.Manage", "Create, edit, duplicate, and delete item recipes"),
        new(PermPurchasesView, "Purchases.View", "View purchase orders and goods receipts"),
        new(PermPurchasesManage, "Purchases.Manage", "Create, edit, and cancel draft purchase orders"),
        new(PermPurchasesApprove, "Purchases.Approve", "Approve and cancel approved purchase orders"),
        new(PermPurchasesReceive, "Purchases.Receive", "Receive goods against approved purchase orders"),
        new(PermGoodsReceiptsView, "GoodsReceipts.View", "View goods receiving notes"),
        new(PermGoodsReceiptsCreate, "GoodsReceipts.Create", "Create goods receiving notes"),
        new(PermGoodsReceiptsEdit, "GoodsReceipts.Edit", "Edit goods receiving notes"),
        new(PermGoodsReceiptsDelete, "GoodsReceipts.Delete", "Delete goods receiving notes"),
        new(PermGoodsReceiptsPrint, "GoodsReceipts.Print", "Print goods receiving notes"),
    ];

    public static IEnumerable<ApplicationRole> DefaultRoles =>
    [
        new() { Id = AdminRoleId, Name = "Admin", NormalizedName = "ADMIN", Description = "Full system access", ConcurrencyStamp = "e727cd96-79be-4860-9ff8-c4fcb0e267f6" },
        new() { Id = EditorRoleId, Name = "Editor", NormalizedName = "EDITOR", Description = "Can view and edit standard operational records", ConcurrencyStamp = "0002ffa9-791c-4d5a-874c-450a380349e4" },
        new() { Id = ViewerRoleId, Name = "Viewer", NormalizedName = "VIEWER", Description = "Read-only access", ConcurrencyStamp = "8d31f82b-ad70-4602-a000-23e1e7f5d4f2" },
    ];

    public static IEnumerable<RolePermission> DefaultRolePermissions =>
    [
        // Admin — all permissions
        new(AdminRoleId, PermOrdersView),
        new(AdminRoleId, PermOrdersEdit),
        new(AdminRoleId, PermOrdersDelete),
        new(AdminRoleId, PermUsersView),
        new(AdminRoleId, PermUsersEdit),
        new(AdminRoleId, PermUsersDelete),
        new(AdminRoleId, PermRolesManage),
        new(AdminRoleId, PermDefinitionsView),
        new(AdminRoleId, PermDefinitionsEdit),
        new(AdminRoleId, PermVendorView),
        new(AdminRoleId, PermVendorCreate),
        new(AdminRoleId, PermVendorUpdate),
        new(AdminRoleId, PermVendorDelete),
        new(AdminRoleId, PermCustomerView),
        new(AdminRoleId, PermCustomerCreate),
        new(AdminRoleId, PermCustomerUpdate),
        new(AdminRoleId, PermCustomerDelete),
        new(AdminRoleId, PermAttendanceOverride),
        new(AdminRoleId, PermOvertimePolicyView),
        new(AdminRoleId, PermOvertimePolicyManage),
        new(AdminRoleId, PermOvertimeRequestView),
        new(AdminRoleId, PermOvertimeRequestApprove),
        new(AdminRoleId, PermOvertimeAdjustmentManage),
        new(AdminRoleId, PermPayrollView),
        new(AdminRoleId, PermPayrollManage),
        new(AdminRoleId, PermPayrollApprove),
        new(AdminRoleId, PermPayrollOverride),
        new(AdminRoleId, PermBiometricManage),
        new(AdminRoleId, PermAuditLogsView),
        new(AdminRoleId, PermInventoryView),
        new(AdminRoleId, PermInventoryManage),
        new(AdminRoleId, PermProductsView),
        new(AdminRoleId, PermProductsManage),
        new(AdminRoleId, PermProductionView),
        new(AdminRoleId, PermProductionManage),
        new(AdminRoleId, PermPurchasesView),
        new(AdminRoleId, PermPurchasesManage),
        new(AdminRoleId, PermPurchasesApprove),
        new(AdminRoleId, PermPurchasesReceive),
        new(AdminRoleId, PermGoodsReceiptsView),
        new(AdminRoleId, PermGoodsReceiptsCreate),
        new(AdminRoleId, PermGoodsReceiptsEdit),
        new(AdminRoleId, PermGoodsReceiptsDelete),
        new(AdminRoleId, PermGoodsReceiptsPrint),

        // Editor — standard operational edits (excludes user/role admin, payroll approve/override, OT approval/adjustments, attendance override)
        new(EditorRoleId, PermOrdersView),
        new(EditorRoleId, PermOrdersEdit),
        new(EditorRoleId, PermUsersView),
        new(EditorRoleId, PermDefinitionsView),
        new(EditorRoleId, PermDefinitionsEdit),
        new(EditorRoleId, PermVendorView),
        new(EditorRoleId, PermVendorCreate),
        new(EditorRoleId, PermVendorUpdate),
        new(EditorRoleId, PermCustomerView),
        new(EditorRoleId, PermCustomerCreate),
        new(EditorRoleId, PermCustomerUpdate),
        new(EditorRoleId, PermInventoryView),
        new(EditorRoleId, PermInventoryManage),
        new(EditorRoleId, PermProductsView),
        new(EditorRoleId, PermProductsManage),
        new(EditorRoleId, PermPayrollView),
        new(EditorRoleId, PermOvertimePolicyView),
        new(EditorRoleId, PermOvertimeRequestView),
        new(EditorRoleId, PermProductionView),
        new(EditorRoleId, PermProductionManage),
        new(EditorRoleId, PermPurchasesView),
        new(EditorRoleId, PermPurchasesManage),
        new(EditorRoleId, PermPurchasesReceive),
        new(EditorRoleId, PermGoodsReceiptsView),
        new(EditorRoleId, PermGoodsReceiptsCreate),
        new(EditorRoleId, PermGoodsReceiptsEdit),
        new(EditorRoleId, PermGoodsReceiptsPrint),

        // Viewer — read-only view permissions (excludes AuditLogs.View)
        new(ViewerRoleId, PermOrdersView),
        new(ViewerRoleId, PermUsersView),
        new(ViewerRoleId, PermDefinitionsView),
        new(ViewerRoleId, PermVendorView),
        new(ViewerRoleId, PermCustomerView),
        new(ViewerRoleId, PermOvertimePolicyView),
        new(ViewerRoleId, PermOvertimeRequestView),
        new(ViewerRoleId, PermPayrollView),
        new(ViewerRoleId, PermInventoryView),
        new(ViewerRoleId, PermProductsView),
        new(ViewerRoleId, PermProductionView),
        new(ViewerRoleId, PermPurchasesView),
        new(ViewerRoleId, PermGoodsReceiptsView),
    ];

    public static void Seed(ModelBuilder builder)
    {
        builder.Entity<Permission>().HasData(DefaultPermissions);
        builder.Entity<ApplicationRole>().HasData(DefaultRoles);
        builder.Entity<RolePermission>().HasData(DefaultRolePermissions);
    }
}
