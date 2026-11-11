using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;

namespace SportCourt.Web.Services.Authentication;

internal sealed class StaffCookieEvents(SportCourtDbContext db) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var staffId) &&
            await db.StaffUsers.AnyAsync(staff => staff.Id == staffId && staff.IsActive,
                context.HttpContext.RequestAborted))
        {
            return;
        }

        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(context.Scheme.Name);
    }
}
