using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;

namespace SportCourt.Web.Services.Authentication;

internal static class StaffAccountInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration configuration,
        CancellationToken cancellationToken)
    {
        var settings = configuration.GetSection("StaffBootstrap");
        var userName = settings["UserName"]?.Trim();
        var password = settings["Password"];
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SportCourtDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);

        // Reserve the key range so concurrent starts cannot both seed an empty table.
        if (!await db.StaffUsers.FromSqlRaw("SELECT * FROM [dbo].[StaffUsers] WITH (UPDLOCK)")
            .AnyAsync(cancellationToken))
        {
            var displayName = settings["DisplayName"]?.Trim();
            if (string.IsNullOrEmpty(displayName))
            {
                displayName = userName;
            }

            if (userName.Length > 100 || displayName.Length > 120)
            {
                throw new InvalidOperationException(
                    "StaffBootstrap:UserName and StaffBootstrap:DisplayName must fit in 100 and 120 characters, respectively.");
            }

            var staff = new StaffUser
            {
                UserName = userName,
                DisplayName = displayName,
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<StaffUser>>();
            staff.PasswordHash = hasher.HashPassword(staff, password);
            db.StaffUsers.Add(staff);
            await db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }
}
