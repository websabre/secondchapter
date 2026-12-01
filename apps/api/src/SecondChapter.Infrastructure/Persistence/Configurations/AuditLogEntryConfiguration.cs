using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SecondChapter.Domain.Auditing;

namespace SecondChapter.Infrastructure.Persistence.Configurations;

internal sealed class AuditLogEntryConfiguration : IEntityTypeConfiguration<AuditLogEntry>
{
    public void Configure(EntityTypeBuilder<AuditLogEntry> b)
    {
        b.ToTable("audit_log");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.Actor).HasMaxLength(AuditLogEntry.MaxActorLength).IsRequired();
        b.Property(x => x.ActorType).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.Action).HasMaxLength(AuditLogEntry.MaxActionLength).IsRequired();
        b.Property(x => x.Target).HasMaxLength(AuditLogEntry.MaxTargetLength);
        b.Property(x => x.Detail).HasMaxLength(AuditLogEntry.MaxDetailLength);
        b.Property(x => x.At).IsRequired();
        b.HasIndex(x => x.At);
        b.HasIndex(x => new { x.Actor, x.At });
    }
}
