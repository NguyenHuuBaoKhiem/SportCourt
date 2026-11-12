using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;
using SportCourt.Web.Services.Authentication;
using SportCourt.Web.Services.Payments;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);
    builder.Configuration.AddEnvironmentVariables();
}

var connectionString = builder.Configuration.GetConnectionString("SportCourt")
    ?? throw new InvalidOperationException(
        "Missing ConnectionStrings:SportCourt. Copy appsettings.Local.example.json to appsettings.Local.json and set your local SQL password.");

builder.Services.AddControllersWithViews();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = ".SportCourt.Staff";
        options.LoginPath = "/StaffAuth/Login";
        options.EventsType = typeof(StaffCookieEvents);
    });
builder.Services.AddScoped<StaffCookieEvents>();
builder.Services.AddScoped<IPasswordHasher<StaffUser>, PasswordHasher<StaffUser>>();
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient<VnpayQueryDr>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("SportCourt/1.0");
});
builder.Services.AddHostedService<ExpiredBookingService>();
builder.Services.AddDbContext<SportCourtDbContext>(options =>
    options.UseSqlServer(connectionString));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await StaffAccountInitializer.InitializeAsync(app.Services, app.Configuration,
        app.Lifetime.ApplicationStopping);
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

