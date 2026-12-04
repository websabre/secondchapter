using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SecondChapter.Domain.Billing;
using SecondChapter.Domain.Members;

namespace SecondChapter.Infrastructure.Persistence.Configurations;

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> b)
    {
        b.ToTable("payments");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        // Payments are financial records: kept (with the member id) when an account is deleted is a counsel
        // question; for now they cascade with the member. TODO(counsel): tax/accounting retention.
        b.HasOne<Member>().WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Cascade);
        b.Property(x => x.PlanCode).HasMaxLength(30);
        b.Property(x => x.IdempotencyKey).HasMaxLength(64);
        b.HasIndex(x => new { x.MemberId, x.IdempotencyKey }).IsUnique();
        b.Property(x => x.GatewayOrderId).HasMaxLength(64);
        b.HasIndex(x => x.GatewayOrderId).IsUnique();
        b.Property(x => x.GatewaySubscriptionId).HasMaxLength(64);
        b.HasIndex(x => x.GatewaySubscriptionId);
        b.Property(x => x.GatewayPaymentId).HasMaxLength(64);
        b.HasIndex(x => x.GatewayPaymentId).IsUnique();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.FailureReason).HasMaxLength(100);
        b.Property(x => x.TermsVersion).HasDefaultValue(1);
    }
}

internal sealed class SubscriptionConfiguration : IEntityTypeConfiguration<Subscription>
{
    public void Configure(EntityTypeBuilder<Subscription> b)
    {
        b.ToTable("subscriptions");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasOne<Member>().WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Cascade);
        b.Property(x => x.PlanCode).HasMaxLength(30);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.GatewaySubscriptionId).HasMaxLength(64);
        b.HasIndex(x => new { x.MemberId, x.Status });
        b.HasIndex(x => new { x.Status, x.EndsAt });
    }
}

internal sealed class ProcessedWebhookConfiguration : IEntityTypeConfiguration<ProcessedWebhook>
{
    public void Configure(EntityTypeBuilder<ProcessedWebhook> b)
    {
        b.ToTable("processed_webhooks");
        b.HasKey(x => x.EventId);
        b.Property(x => x.EventId).HasMaxLength(100);
        b.Property(x => x.Type).HasMaxLength(60);
    }
}
