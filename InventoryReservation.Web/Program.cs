using InventoryReservation.Web.Data;
using InventoryReservation.Web.Reservations;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();

var databasePath = Path.Combine(builder.Environment.ContentRootPath, "inventory.db");
builder.Services.AddDbContext<InventoryDbContext>(option =>
    option.UseSqlite(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
    {
        DataSource = databasePath
    }.ToString()));
builder.Services.AddScoped<ReservationService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
