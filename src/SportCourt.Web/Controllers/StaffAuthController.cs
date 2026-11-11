using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;
using SportCourt.Web.ViewModels;

namespace SportCourt.Web.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StaffAuthController(SportCourtDbContext db, IPasswordHasher<StaffUser> hasher)
    : Controller
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login([FromQuery] string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction(nameof(AdminHomeController.Index), "AdminHome");
        }

        return View(new StaffLoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(StaffLoginViewModel input, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        var userName = input.UserName.Trim();
        var staff = await db.StaffUsers.AsNoTracking()
            .SingleOrDefaultAsync(user => user.UserName == userName, cancellationToken);

        if (staff is not { IsActive: true } || !PasswordMatches(staff, input.Password))
        {
            ModelState.AddModelError(string.Empty, "Tên đăng nhập hoặc mật khẩu không đúng.");
            return View(input);
        }

        var scheme = CookieAuthenticationDefaults.AuthenticationScheme;
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, staff.Id.ToString(CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.Name, staff.DisplayName)
        ], scheme);
        await HttpContext.SignInAsync(scheme, new ClaimsPrincipal(identity));

        return Url.IsLocalUrl(input.ReturnUrl)
            ? LocalRedirect(input.ReturnUrl)
            : RedirectToAction(nameof(AdminHomeController.Index), "AdminHome");
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    private bool PasswordMatches(StaffUser staff, string password)
    {
        try
        {
            return hasher.VerifyHashedPassword(staff, staff.PasswordHash, password)
                != PasswordVerificationResult.Failed;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
