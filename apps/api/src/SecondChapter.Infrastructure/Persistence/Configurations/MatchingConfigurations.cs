using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SecondChapter.Domain.Matching;
using SecondChapter.Domain.Members;

namespace SecondChapter.Infrastructure.Persistence.Configurations;

internal sealed class RequestConfiguration : IEntityTypeConfiguration<Request>
{
    public void Configure(EntityTypeBuilder<Request> b)
    {
        b.ToTable("requests");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.HasOne<Member>().WithMany().HasForeignKey(x => x.FromMemberId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Member>().WithMany().HasForeignKey(x => x.ToMemberId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.ToMemberId, x.Status });
        b.HasIndex(x => new { x.FromMemberId, x.ToMemberId, x.Kind });
        b.HasIndex(x => new { x.Status, x.ExpiresAt });
        b.Ignore(x => x.IsOpen);
    }
}

internal sealed class MatchConfiguration : IEntityTypeConfiguration<Match>
{
    public void Configure(EntityTypeBuilder<Match> b)
    {
        b.ToTable("matches");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.State).HasConversion<string>().HasMaxLength(20);
        b.HasOne<Member>().WithMany().HasForeignKey(x => x.MemberA).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Member>().WithMany().HasForeignKey(x => x.MemberB).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.MemberA, x.MemberB }).IsUnique(); // one row per pair
        b.HasIndex(x => x.MemberB);
        b.Ignore(x => x.IsActive);
        b.Ignore(x => x.OpenRung);
        b.OwnsMany(x => x.Grants, g =>
        {
            g.ToTable("reveal_grants");
            g.WithOwner().HasForeignKey(x => x.MatchId);
            g.HasKey(x => new { x.MatchId, x.Rung });
        });
        b.Navigation(x => x.Grants).HasField("_grants").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class SearchFilterConfiguration : IEntityTypeConfiguration<SearchFilter>
{
    public void Configure(EntityTypeBuilder<SearchFilter> b)
    {
        b.ToTable("search_filters");
        b.HasKey(x => x.MemberId);
        b.HasOne<Member>().WithOne().HasForeignKey<SearchFilter>(x => x.MemberId).OnDelete(DeleteBehavior.Cascade);
        b.Property(x => x.CityCode).HasMaxLength(30);
        b.Property(x => x.Children).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Community).HasMaxLength(40);
    }
}

internal sealed class DailyMatchConfiguration : IEntityTypeConfiguration<DailyMatch>
{
    public void Configure(EntityTypeBuilder<DailyMatch> b)
    {
        b.ToTable("daily_matches");
        b.HasKey(x => new { x.MemberId, x.Date, x.CandidateId });
        b.HasOne<Member>().WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Member>().WithMany().HasForeignKey(x => x.CandidateId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class PassConfiguration : IEntityTypeConfiguration<Pass>
{
    public void Configure(EntityTypeBuilder<Pass> b)
    {
        b.ToTable("passes");
        b.HasKey(x => new { x.MemberId, x.TargetId });
        b.HasOne<Member>().WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Member>().WithMany().HasForeignKey(x => x.TargetId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class BlockConfiguration : IEntityTypeConfiguration<Block>
{
    public void Configure(EntityTypeBuilder<Block> b)
    {
        b.ToTable("blocks");
        b.HasKey(x => new { x.BlockerId, x.BlockedId });
        b.HasOne<Member>().WithMany().HasForeignKey(x => x.BlockerId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Member>().WithMany().HasForeignKey(x => x.BlockedId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => x.BlockedId);
    }
}
