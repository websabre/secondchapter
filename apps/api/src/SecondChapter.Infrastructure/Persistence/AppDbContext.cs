using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Billing;
using SecondChapter.Domain.Matching;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Messaging;
using SecondChapter.Domain.Safety;
using SecondChapter.Domain.Support;
using SecondChapter.Domain.Profiles;
using SecondChapter.Domain.Verification;
using SecondChapter.Domain.Waitlist;
using SecondChapter.Infrastructure.Staff;

namespace SecondChapter.Infrastructure.Persistence;

/// <summary>
/// The single database context for the modular monolith. Staff identity (admin console)
/// lives in the "staff" schema; member data will live in "public" from M1 onwards.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<StaffUser, StaffRole, Guid>(options)
{
    public const string StaffSchema = "staff";

    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();
    public DbSet<AuditLogIp> AuditLogIps => Set<AuditLogIp>();
    public DbSet<WaitlistEntry> WaitlistEntries => Set<WaitlistEntry>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<MemberProfile> MemberProfiles => Set<MemberProfile>();
    public DbSet<MemberConsent> MemberConsents => Set<MemberConsent>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<VerificationCase> VerificationCases => Set<VerificationCase>();
    public DbSet<VerificationDocument> VerificationDocuments => Set<VerificationDocument>();
    public DbSet<ChapterCard> ChapterCards => Set<ChapterCard>();
    public DbSet<Photo> Photos => Set<Photo>();
    public DbSet<Request> Requests => Set<Request>();
    public DbSet<Match> Matches => Set<Match>();
    public DbSet<SearchFilter> SearchFilters => Set<SearchFilter>();
    public DbSet<DailyMatch> DailyMatches => Set<DailyMatch>();
    public DbSet<Pass> Passes => Set<Pass>();
    public DbSet<Block> Blocks => Set<Block>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<ProcessedWebhook> ProcessedWebhooks => Set<ProcessedWebhook>();
    public DbSet<SecondChapter.Domain.Ops.FunnelDay> FunnelDays => Set<SecondChapter.Domain.Ops.FunnelDay>();
    public DbSet<SecondChapter.Domain.Ops.HealthReport> HealthReports => Set<SecondChapter.Domain.Ops.HealthReport>();
    public DbSet<SecondChapter.Domain.Ops.Feedback> Feedback => Set<SecondChapter.Domain.Ops.Feedback>();
    public DbSet<SecondChapter.Domain.Ops.FeedbackPromptState> FeedbackPromptStates => Set<SecondChapter.Domain.Ops.FeedbackPromptState>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Identity tables go to their own schema so member tables never mix with staff ones.
        builder.Entity<StaffUser>().ToTable("users", StaffSchema);
        builder.Entity<StaffRole>().ToTable("roles", StaffSchema);
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserRole<Guid>>().ToTable("user_roles", StaffSchema);
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserClaim<Guid>>().ToTable("user_claims", StaffSchema);
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserLogin<Guid>>().ToTable("user_logins", StaffSchema);
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityRoleClaim<Guid>>().ToTable("role_claims", StaffSchema);
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserToken<Guid>>().ToTable("user_tokens", StaffSchema);

        builder.HasSequence<long>("ticket_numbers").StartsAt(1001);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
