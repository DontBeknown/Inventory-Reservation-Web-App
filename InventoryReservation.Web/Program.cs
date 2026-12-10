using InventoryReservation.Web.Areas.Identity;
using InventoryReservation.Web.Catalog;
using InventoryReservation.Web.Data;
using InventoryReservation.Web.Demo;
using InventoryReservation.Web.Reservations;
using InventoryReservation.Web.Stock;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var command = args.FirstOrDefault();
var provisionStaff = command == "--provision-staff";
var setupDemo = command == "--setup-demo";
if ((provisionStaff && args.Length != 2) || (setupDemo && args.Length != 1))
{
    Console.Error.WriteLine("Use --provision-staff <email> or --setup-demo.");
    return 1;
}

var builder = WebApplication.CreateBuilder(provisionStaff || setupDemo ? [] : args);

builder.Services.AddDbContext<StockroomDbContext>((services, options) =>
    options.UseNpgsql(services.GetRequiredService<IConfiguration>().GetConnectionString("Stockroom")
        ?? throw new InvalidOperationException("Configure ConnectionStrings:Stockroom.")));
builder.Services.AddIdentity<IdentityUser, IdentityRole>(options => options.User.RequireUniqueEmail = true)
    .AddEntityFrameworkStores<StockroomDbContext>();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Identity/Account/Login";
    options.AccessDeniedPath = "/Identity/Account/AccessDenied";
});
builder.Services.AddAuthorization(options =>
    options.AddPolicy(StaffAccess.Policy, policy => policy.RequireRole(StaffAccess.Policy)));
builder.Services.AddRazorPages(options => options.Conventions.AuthorizeFolder("/", StaffAccess.Policy));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<StockroomClock>();
builder.Services.AddScoped<ItemWriteTransaction>();
builder.Services.AddCatalog();
builder.Services.AddReservations();
builder.Services.AddStock();
builder.Services.AddSingleton(services => TimeZoneInfo.FindSystemTimeZoneById(
    services.GetRequiredService<IConfiguration>()["Stockroom:TimeZone"]
        ?? throw new InvalidOperationException("Configure Stockroom:TimeZone with the stockroom's time zone.")));

var app = builder.Build();
_ = app.Services.GetRequiredService<TimeZoneInfo>();

if (setupDemo)
    return await DemoCommand.RunAsync(app);

if (provisionStaff)
{
    var password = Environment.GetEnvironmentVariable("STOCKROOM_STAFF_PASSWORD");
    if (string.IsNullOrEmpty(password))
    {
        Console.Error.WriteLine("Set STOCKROOM_STAFF_PASSWORD before provisioning a staff account.");
        return 1;
    }

    await using var scope = app.Services.CreateAsyncScope();
    var result = await StaffAccess.ProvisionAsync(scope.ServiceProvider, args[1], password);
    foreach (var error in result.Errors)
        Console.Error.WriteLine(error.Description);

    if (result.Succeeded)
        Console.WriteLine("Staff account provisioned.");

    return result.Succeeded ? 0 : 1;
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets();
app.MapRazorPages();
await app.RunAsync();
return 0;

public partial class Program;
