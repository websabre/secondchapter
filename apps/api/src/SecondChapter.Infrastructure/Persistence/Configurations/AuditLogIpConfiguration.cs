using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SecondChapter.Domain.Auditing;

namespace SecondChapter.Infrastructure.Persistence.Configurations;

internal sealed class AuditLogIpConfiguration : IEntityTypeConfiguration<AuditLogIp>
{
    public void Configure(EntityTypeBuilder<AuditLogIp> b)
    {
        b.ToTable("audit_log_ip");
        b.HasKey(x => x.AuditId);
        b.Property(x => x.AuditId).ValueGeneratedNever();
        b.Property(x => x.Ip).HasMaxLength(45).IsRequired();
        b.HasOne<AuditLogEntry>().WithOne().HasForeignKey<AuditLogIp>(x => x.AuditId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.MaskedAt);
    }
}
