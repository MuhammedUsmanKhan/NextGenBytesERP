using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using NextGenBytes.ERP.Domain.Audit;
using NextGenBytes.ERP.Domain.Authentication;
using NextGenBytes.ERP.Domain.Definitions;
using NextGenBytes.ERP.Domain.Inventory;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Production;
using NextGenBytes.ERP.Domain.Products;
using NextGenBytes.ERP.Domain.Purchases;
using NextGenBytes.ERP.Domain.SalesOrders;
using NextGenBytes.ERP.Infrastructure.Identity;
using NextGenBytes.ERP.Infrastructure.Persistence.Seed;
using InvEntity = NextGenBytes.ERP.Domain.Inventory.Inventory;

namespace NextGenBytes.ERP.Infrastructure.Persistence;

public sealed class AppDbContext
    : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>
{
    private static readonly HashSet<string> SensitiveAuditProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        "PasswordHash",
        "SecurityStamp",
        "ConcurrencyStamp",
        "CommKey",
        "BankAccountNumber",
        "TokenHash",
        "NormalizedUserName",
        "NormalizedEmail",
        "RowVersion"
    };

    private readonly IHttpContextAccessor? _httpContextAccessor;

    public AppDbContext(DbContextOptions<AppDbContext> options, IHttpContextAccessor? httpContextAccessor = null)
        : base(options)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<MainCategory> MainCategories => Set<MainCategory>();
    public DbSet<SubCategory> SubCategories => Set<SubCategory>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<ProductGroup> ProductGroups => Set<ProductGroup>();
    public DbSet<Transporter> Transporters => Set<Transporter>();
    public DbSet<ProductType> ProductTypes => Set<ProductType>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Sequence> Sequences => Set<Sequence>();
    public DbSet<Unit> Units => Set<Unit>();
    public DbSet<Department> Departments => Set<Department>();

    public DbSet<Product> Products => Set<Product>();

    // Production Module
    public DbSet<ItemRecipe> ItemRecipes => Set<ItemRecipe>();
    public DbSet<ItemRecipeItem> ItemRecipeItems => Set<ItemRecipeItem>();
    public DbSet<MaterialRequirement> MaterialRequirements => Set<MaterialRequirement>();
    public DbSet<MaterialRequirementItem> MaterialRequirementItems => Set<MaterialRequirementItem>();
    public DbSet<MaterialRequirementBreakdownNode> MaterialRequirementBreakdownNodes => Set<MaterialRequirementBreakdownNode>();
    public DbSet<StockReservation> StockReservations => Set<StockReservation>();

    public DbSet<SalesOrder> SalesOrders => Set<SalesOrder>();
    public DbSet<SalesOrderDepartment> SalesOrderDepartments => Set<SalesOrderDepartment>();
    public DbSet<SalesOrderItem> SalesOrderItems => Set<SalesOrderItem>();

    // Purchases Module
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderItem> PurchaseOrderItems => Set<PurchaseOrderItem>();
    public DbSet<PurchaseOrderClaim> PurchaseOrderClaims => Set<PurchaseOrderClaim>();
    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();
    public DbSet<GoodsReceiptItem> GoodsReceiptItems => Set<GoodsReceiptItem>();
    public DbSet<GoodsReceiptClaimAllocation> GoodsReceiptClaimAllocations => Set<GoodsReceiptClaimAllocation>();

    public DbSet<OpeningStock> OpeningStocks => Set<OpeningStock>();
    public DbSet<InvEntity> Inventories => Set<InvEntity>();
    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();

    // Payroll Module
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<EmployeeContract> EmployeeContracts => Set<EmployeeContract>();
    public DbSet<ShiftDefinition> ShiftDefinitions => Set<ShiftDefinition>();
    public DbSet<BiometricDevice> BiometricDevices => Set<BiometricDevice>();
    public DbSet<RawPunchLog> RawPunchLogs => Set<RawPunchLog>();
    public DbSet<DailyAttendance> DailyAttendances => Set<DailyAttendance>();
    public DbSet<CompanyCalendarHoliday> CompanyCalendarHolidays => Set<CompanyCalendarHoliday>();
    public DbSet<CompanyAttendanceRule> CompanyAttendanceRules => Set<CompanyAttendanceRule>();
    public DbSet<ShiftRosterAssignment> ShiftRosterAssignments => Set<ShiftRosterAssignment>();
    public DbSet<AttendanceSummary> AttendanceSummaries => Set<AttendanceSummary>();
    public DbSet<AttendanceSummaryAudit> AttendanceSummaryAudits => Set<AttendanceSummaryAudit>();
    public DbSet<LoanAndAdvance> LoansAndAdvances => Set<LoanAndAdvance>();
    public DbSet<PayrollRun> PayrollRuns => Set<PayrollRun>();
    public DbSet<Payslip> Payslips => Set<Payslip>();
    public DbSet<PayslipDenomination> PayslipDenominations => Set<PayslipDenomination>();

    // Overtime Module Extensions
    public DbSet<OvertimePolicy> OvertimePolicies => Set<OvertimePolicy>();
    public DbSet<EmployeeOvertimePolicy> EmployeeOvertimePolicies => Set<EmployeeOvertimePolicy>();
    public DbSet<OvertimeRequest> OvertimeRequests => Set<OvertimeRequest>();
    public DbSet<MonthlyOvertimeAdjustment> MonthlyOvertimeAdjustments => Set<MonthlyOvertimeAdjustment>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        AuthSeedData.Seed(builder);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var captured = CaptureAuditEntries();
        bool manageTransaction = captured.Count > 0 && Database.IsRelational() && Database.CurrentTransaction is null;

        if (manageTransaction)
        {
            await using var tx = await Database.BeginTransactionAsync(cancellationToken);
            var result = await base.SaveChangesAsync(cancellationToken);
            PersistCapturedAuditEntries(captured);
            await base.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return result;
        }
        else
        {
            var result = await base.SaveChangesAsync(cancellationToken);
            if (captured.Count > 0)
            {
                PersistCapturedAuditEntries(captured);
                await base.SaveChangesAsync(cancellationToken);
            }
            return result;
        }
    }

    private void PersistCapturedAuditEntries(List<(AuditLog Log, EntityEntry Entry)> captured)
    {
        foreach (var (log, entry) in captured)
        {
            if (log.EntityId == Guid.Empty)
            {
                log.EntityId = GetEntityId(entry);
            }
            AuditLogs.Add(log);
        }
    }

    private List<(AuditLog Log, EntityEntry Entry)> CaptureAuditEntries()
    {
        var entries = new List<(AuditLog, EntityEntry)>();
        var user = _httpContextAccessor?.HttpContext?.User;
        var sub = user?.FindFirstValue(ClaimTypes.NameIdentifier) ?? user?.FindFirstValue("sub");
        var name = user?.Identity?.Name;
        var userId = !string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(sub)
            ? $"{name} ({sub})"
            : (sub ?? name ?? "system");

        if (userId.Length > 256)
            userId = userId[..256];

        var ipAddress = _httpContextAccessor?.HttpContext?.Connection?.RemoteIpAddress?.ToString();

        var changedEntries = ChangeTracker.Entries()
            .Where(e => e.Entity is not AuditLog &&
                        e.Entity is not Sequence &&
                        e.Entity is not RefreshToken &&
                        e.Entity is not PayslipDenomination &&
                        e.Entity is not GoodsReceipt &&
                        e.Entity is not GoodsReceiptItem &&
                        e.Entity is not GoodsReceiptClaimAllocation &&
                        e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();

        foreach (var entry in changedEntries)
        {
            var entityType = entry.Entity.GetType().Name;
            var entityId = GetEntityId(entry);
            var action = entry.State switch
            {
                EntityState.Added => "Created",
                EntityState.Modified => "Updated",
                EntityState.Deleted => "Deleted",
                _ => "Unknown"
            };

            string? oldValues = null;
            string? newValues = null;

            if (entry.State == EntityState.Modified)
            {
                var changedOld = new Dictionary<string, object?>();
                var changedNew = new Dictionary<string, object?>();

                foreach (var prop in entry.Properties)
                {
                    if (prop.IsModified &&
                        prop.Metadata.Name != "UpdatedAt" &&
                        prop.Metadata.Name != "UpdatedBy" &&
                        prop.Metadata.Name != "RowVersion")
                    {
                        bool redact = SensitiveAuditProperties.Contains(prop.Metadata.Name);
                        changedOld[prop.Metadata.Name] = redact ? "[REDACTED]" : prop.OriginalValue;
                        changedNew[prop.Metadata.Name] = redact ? "[REDACTED]" : prop.CurrentValue;
                    }
                }

                if (changedOld.Count == 0)
                    continue; // Skip noisy no-op/heartbeat saves

                oldValues = JsonSerializer.Serialize(changedOld);
                newValues = JsonSerializer.Serialize(changedNew);
            }
            else if (entry.State == EntityState.Added)
            {
                newValues = JsonSerializer.Serialize(SerializeValuesRedacted(entry.CurrentValues));
            }
            else if (entry.State == EntityState.Deleted)
            {
                oldValues = JsonSerializer.Serialize(SerializeValuesRedacted(entry.OriginalValues));
            }

            var log = new AuditLog
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Entity = entityType,
                EntityId = entityId,
                Action = action,
                OldValues = oldValues,
                NewValues = newValues,
                IPAddress = ipAddress,
                CreatedAt = DateTime.UtcNow
            };

            entries.Add((log, entry));
        }

        return entries;
    }

    private static Dictionary<string, object?> SerializeValuesRedacted(PropertyValues values)
    {
        var dict = new Dictionary<string, object?>(values.Properties.Count);
        foreach (var prop in values.Properties)
        {
            dict[prop.Name] = SensitiveAuditProperties.Contains(prop.Name)
                ? "[REDACTED]"
                : values[prop.Name];
        }
        return dict;
    }

    private static Guid GetEntityId(EntityEntry entry)
    {
        var key = entry.Properties.FirstOrDefault(p => p.Metadata.IsPrimaryKey());
        return key?.CurrentValue is Guid guid ? guid : Guid.Empty;
    }
}
