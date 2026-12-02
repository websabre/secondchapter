using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SecondChapter.Domain.Members;

namespace SecondChapter.Infrastructure.Persistence.Configurations;

internal sealed class MemberConfiguration : IEntityTypeConfiguration<Member>
{
    public void Configure(EntityTypeBuilder<Member> b)
    {
        b.ToTable("members");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Phone).HasMaxLength(16).IsRequired();
        b.HasIndex(x => x.Phone).IsUnique(); // one person, one account
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.Language).HasMaxLength(5).IsRequired();
        b.HasIndex(x => x.LastActiveAt);
        b.HasIndex(x => new { x.Status, x.DeletionRequestedAt });
        b.HasOne(x => x.Profile).WithOne().HasForeignKey<MemberProfile>(p => p.MemberId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Profile).AutoInclude();
    }
}

internal sealed class MemberProfileConfiguration : IEntityTypeConfiguration<MemberProfile>
{
    public void Configure(EntityTypeBuilder<MemberProfile> b)
    {
        b.ToTable("member_profiles");
        b.HasKey(x => x.MemberId);
        b.Property(x => x.Name).HasMaxLength(MemberProfile.MaxNameLength);
        b.Property(x => x.Gender).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.FamilyName).HasMaxLength(MemberProfile.MaxNameLength);
        b.Property(x => x.CityCode).HasMaxLength(30);
        b.Property(x => x.Community).HasMaxLength(40);
        b.Ignore(x => x.HasIdentity);
        b.Ignore(x => x.HasDetails);
        b.HasIndex(x => x.CityCode);
    }
}

internal sealed class MemberConsentConfiguration : IEntityTypeConfiguration<MemberConsent>
{
    public void Configure(EntityTypeBuilder<MemberConsent> b)
    {
        b.ToTable("member_consents");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Purpose).HasMaxLength(40).IsRequired();
        b.Property(x => x.Language).HasMaxLength(5).IsRequired();
        b.Property(x => x.Text).HasMaxLength(2000).IsRequired();
        b.HasIndex(x => new { x.MemberId, x.Purpose });
        b.HasOne<Member>().WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.ToTable("refresh_tokens");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasIndex(x => x.FamilyId);
        b.Property(x => x.DeviceId).HasMaxLength(64).IsRequired();
        b.Property(x => x.RevokedReason).HasMaxLength(30);
        b.HasOne<Member>().WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Cascade);
    }
}
