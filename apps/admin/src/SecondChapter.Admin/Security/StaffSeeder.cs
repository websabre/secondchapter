using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SecondChapter.Application.Abstractions;
using SecondChapter.Application.Staff;
using SecondChapter.Domain.Auditing;
using SecondChapter.Infrastructure.Staff;

namespace SecondChapter.Admin.Security;

/// <summary>
/// Ensures the staff roles exist and, only when there are no staff accounts at all, creates the first
/// admin from secrets (Admin__Seed__Email / Admin__Seed__Password). There is no self-registration.
/// </summary>
public static class StaffSeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration config, ILogger logger, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<StaffRole>>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<StaffUser>>();

        foreach (var role in StaffRoles.All)
        {
            if (!await roles.RoleExistsAsync(role))
            {
                Throw(await roles.CreateAsync(new StaffRole(role)), $"create role {role}");
            }
        }

        if (await users.Users.AnyAsync(ct))
        {
            return;
        }

        var email = config["Admin:Seed:Email"];
        var password = config["Admin:Seed:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("No staff accounts exist and Admin:Seed:Email / Admin:Seed:Password are not set; nobody can sign in");
            return;
        }

        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var admin = new StaffUser
        {
            Id = Guid.CreateVersion7(),
            UserName = email.Trim(),
            Email = email.Trim(),
            EmailConfirmed = true,
            DisplayName = config["Admin:Seed:DisplayName"] is { Length: > 0 } n ? n : "Admin",
            CreatedAt = clock.GetUtcNow(),
        };
        Throw(await users.CreateAsync(admin, password), "create seed admin");
        Throw(await users.AddToRoleAsync(admin, StaffRoles.Admin), "assign admin role");

        await scope.ServiceProvider.GetRequiredService<IAuditWriter>().AppendAsync(
            AuditLogEntry.Create(AuditActorType.System, "system", AuditActions.StaffSeeded, clock.GetUtcNow(),
                StaffLoginAudit.ActorFor(admin), "role=admin"), cancellationToken: ct);

        logger.LogInformation("Seeded the first admin account {StaffId}; authenticator enrolment is required at first sign-in", admin.Id);
    }

    private static void Throw(IdentityResult result, string what)
    {
        if (!result.Succeeded)
        {
            // Error codes only; descriptions can echo input.
            throw new InvalidOperationException($"Staff seeding failed to {what}: {string.Join(", ", result.Errors.Select(e => e.Code))}");
        }
    }
}
