using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Payroll;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations.Payroll;

public sealed class EmployeeOvertimePolicyConfiguration : IEntityTypeConfiguration<EmployeeOvertimePolicy>
{
    public void Configure(EntityTypeBuilder<EmployeeOvertimePolicy> builder)
    {
        builder.ToTable("EmployeeOvertimePolicies");

        builder.HasKey(x => x.Id);

        builder.HasOne(x => x.Employee)
            .WithMany(e => e.OvertimePolicies)
            .HasForeignKey(x => x.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.OvertimePolicy)
            .WithMany(p => p.EmployeeAssignments)
            .HasForeignKey(x => x.OvertimePolicyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.CreatedBy)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.UpdatedBy)
            .HasMaxLength(100);

        builder.HasQueryFilter(x => !x.Employee.IsDeleted);

        builder.HasIndex(x => new { x.EmployeeId, x.EffectiveFrom });
    }
}
