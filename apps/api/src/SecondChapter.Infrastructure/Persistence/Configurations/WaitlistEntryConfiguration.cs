using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SecondChapter.Domain.Waitlist;

namespace SecondChapter.Infrastructure.Persistence.Configurations;

internal sealed class WaitlistEntryConfiguration : IEntityTypeConfiguration<WaitlistEntry>
{
    public void Configure(EntityTypeBuilder<WaitlistEntry> b)
    {
        b.ToTable("waitlist_entries");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(WaitlistEntry.MaxNameLength).IsRequired();
        b.Property(x => x.Phone).HasMaxLength(16).IsRequired();
        b.HasIndex(x => x.Phone).IsUnique();
        b.Property(x => x.City).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.Language).HasMaxLength(5).IsRequired();
        b.Property(x => x.ConsentPurpose).HasMaxLength(40).IsRequired();
        b.Property(x => x.ConsentText).HasMaxLength(2000).IsRequired();
        b.HasIndex(x => x.CreatedAt);
    }
}
