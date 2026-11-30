using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace SportCourt.Web.Services.Chat;

public sealed class ChatSession(IDataProtectionProvider protection)
{
    private const string CookieName = ".SportCourt.Chat";
    private readonly IDataProtector protector = protection.CreateProtector("SportCourt.CustomerChat.v1");

    public Guid GetOrCreate(HttpContext context)
    {
        if (Read(context) is { } existing) return existing;
        var id = Guid.NewGuid();
        var expiry = DateTimeOffset.UtcNow.AddDays(30);
        context.Response.Cookies.Append(CookieName,
            protector.Protect($"{id:N}:{expiry.ToUnixTimeSeconds()}"),
            new CookieOptions
            {
                HttpOnly = true, Secure = context.Request.IsHttps, SameSite = SameSiteMode.Strict,
                IsEssential = true, Expires = expiry, Path = context.Request.PathBase.HasValue ? context.Request.PathBase.Value : "/"
            });
        return id;
    }

    public Guid? Read(HttpContext? context)
    {
        if (context is null || !context.Request.Cookies.TryGetValue(CookieName, out var cookie)) return null;
        try
        {
            var parts = protector.Unprotect(cookie).Split(':');
            return parts.Length == 2 && Guid.TryParseExact(parts[0], "N", out var id) &&
                long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var expiry) &&
                expiry > DateTimeOffset.UtcNow.ToUnixTimeSeconds() ? id : null;
        }
        catch (Exception error) when (error is CryptographicException or FormatException)
        {
            return null;
        }
    }
}
