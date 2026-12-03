using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Ops;

namespace SecondChapter.Infrastructure.Persistence.Configurations;

internal sealed class FunnelDayConfiguration : IEntityTypeConfiguration<FunnelDay>
{
    public void Configure(EntityTypeBuilder<FunnelDay> b)
    {
        b.ToTable("funnel_daily");
        b.HasKey(x => new { x.Day, x.Event });
        b.Property(x => x.Event).HasMaxLength(40);
    }
}

internal sealed class HealthReportConfiguration : IEntityTypeConfiguration<HealthReport>
{
    public void Configure(EntityTypeBuilder<HealthReport> b)
    {
        b.ToTable("health_reports");
        b.HasKey(x => x.Day);
        b.Property(x => x.Json).HasColumnType("jsonb");
    }
}

internal sealed class FeedbackConfiguration : IEntityTypeConfiguration<Feedback>
{
    public void Configure(EntityTypeBuilder<Feedback> b)
    {
        b.ToTable("feedback");
        b.HasKey(x => x.Id);
        b.Property(x => x.Text).HasMaxLength(1000);
        b.Property(x => x.Context).HasMaxLength(40);
        b.HasIndex(x => x.CreatedAt);
        // Delete means deleted: feedback the member signed goes with the account.
        b.HasOne<Member>().WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class FeedbackPromptStateConfiguration : IEntityTypeConfiguration<FeedbackPromptState>
{
    public void Configure(EntityTypeBuilder<FeedbackPromptState> b)
    {
        b.ToTable("feedback_prompt_state");
        b.HasKey(x => x.MemberId);
        b.HasOne<Member>().WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Cascade);
    }
}
