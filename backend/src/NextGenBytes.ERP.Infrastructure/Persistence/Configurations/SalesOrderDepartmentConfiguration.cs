using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.SalesOrders;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations;

public sealed class SalesOrderDepartmentConfiguration : IEntityTypeConfiguration<SalesOrderDepartment>
{
    public void Configure(EntityTypeBuilder<SalesOrderDepartment> builder)
    {
        builder.ToTable("SalesOrderDepartments");

        builder.HasKey(x => new { x.SalesOrderId, x.DepartmentId });

        builder.HasOne(x => x.SalesOrder)
            .WithMany(s => s.SalesOrderDepartments)
            .HasForeignKey(x => x.SalesOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Department)
            .WithMany()
            .HasForeignKey(x => x.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.DepartmentId);

        builder.HasQueryFilter(x => !x.SalesOrder.IsDeleted && !x.Department.IsDeleted);
    }
}
