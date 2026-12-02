using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Profiles;

namespace SecondChapter.Infrastructure.Persistence.Configurations;

internal sealed class ChapterCardConfiguration : IEntityTypeConfiguration<ChapterCard>
{
    public void Configure(EntityTypeBuilder<ChapterCard> b)
    {
        b.ToTable("chapter_cards");
        b.HasKey(x => x.MemberId);
        b.HasOne<Member>().WithOne().HasForeignKey<ChapterCard>(x => x.MemberId).OnDelete(DeleteBehavior.Cascade);
        b.Property(x => x.MaritalStatus).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.ChildrenLiveWith).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.LivingArrangement).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.Obligations).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.Relocation).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.OneLine).HasMaxLength(ChapterCard.MaxOneLine);
        b.Property(x => x.OneLineStatus).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.OneLineReason).HasMaxLength(40);
        b.Property(x => x.OneLineAppeal).HasMaxLength(500);
        b.Property(x => x.Rungs)
            .HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<Dictionary<string, int>>(v, (JsonSerializerOptions?)null) ?? new Dictionary<string, int>(),
                new ValueComparer<Dictionary<string, int>>(
                    (a, c) => a!.Count == c!.Count && !a.Except(c).Any(),
                    v => v.Aggregate(0, (h, kv) => HashCode.Combine(h, kv.Key.GetHashCode(), kv.Value)),
                    v => new Dictionary<string, int>(v)))
            .HasColumnType("jsonb");
        b.Ignore(x => x.IsComplete);
        b.HasIndex(x => x.OneLineStatus);
    }
}

internal sealed class PhotoConfiguration : IEntityTypeConfiguration<Photo>
{
    public void Configure(EntityTypeBuilder<Photo> b)
    {
        b.ToTable("photos");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasOne<Member>().WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Cascade);
        b.Property(x => x.ClearKey).HasMaxLength(100);
        b.Property(x => x.BlurredKey).HasMaxLength(100);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.ReasonCode).HasMaxLength(40);
        b.Property(x => x.AppealNote).HasMaxLength(500);
        b.HasIndex(x => new { x.MemberId, x.Position });
        b.HasIndex(x => new { x.Status, x.CreatedAt });
    }
}
