# Build an Inventory Reservation Web App with C# and Razor Pages

Build one feature from start to finish. A staff member sees five keyboards, reserves three, and sees two left. A second request for three shows an error, and restarting the app still shows two.

Use Windows PowerShell and a C# editor. Every path you edit is relative to the course folder. Stop the running website with Ctrl+C before moving to the next lesson. Save your files before running a command.

## Lesson 1 — Create and run the website

1. Open PowerShell in the folder containing this guide. Run:

```powershell
dotnet --list-sdks
dotnet new webapp --name InventoryReservation.Web --framework net10.0
dotnet run --project .\InventoryReservation.Web
```

If the first command shows no `10.0` SDK, install the [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) before continuing.

2. Open the `http://localhost:...` address printed by the app. You should see the template welcome page.
3. Open `InventoryReservation.Web` in your editor. Find `InventoryReservation.Web.csproj`, which lists the target framework and packages, and `Program.cs`, which starts the website and registers Razor Pages.

In Unity, the engine starts your scripts. Here, ASP.NET Core starts the app and waits for a browser request. Running the template first gives you a known working starting point. [Microsoft Razor Pages setup tutorial](https://learn.microsoft.com/en-us/aspnet/core/tutorials/razor-pages/razor-pages-start?view=aspnetcore-10.0)

## Lesson 2 — Display one keyboard using GET

1. Replace `InventoryReservation.Web/Pages/Index.cshtml.cs` with:

```csharp
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace InventoryReservation.Web.Pages;

public class IndexModel : PageModel
{
    public string ItemName { get; private set; } = "";
    public int AvailableQuantity { get; private set; }

    public void OnGet()
    {
        ItemName = "Keyboard";
        AvailableQuantity = 5;
    }
}
```

2. Replace `InventoryReservation.Web/Pages/Index.cshtml` with:

```cshtml
@page
@model IndexModel

<h1>Inventory reservation</h1>
<h2>@Model.ItemName</h2>
<p>Available: @Model.AvailableQuantity</p>
```

3. Run `dotnet run --project .\InventoryReservation.Web` again. Expect **Keyboard** and **Available: 5**. Open the browser developer tools, choose **Network**, reload the page, and select the document request. Its method should be `GET`.

A GET asks for the page. `OnGet()` supplies display data, and the Razor template turns it into HTML. Displaying sample data first lets you see that exchange before a database is involved.

## Lesson 3 — Submit a quantity using POST

1. Append this to the end of `InventoryReservation.Web/Pages/Index.cshtml`:

```cshtml
<form method="post" asp-page="/Index">
    <label asp-for="Quantity">Quantity to reserve</label>
    <input asp-for="Quantity" />
    <span asp-validation-for="Quantity"></span>
    <button type="submit">Reserve</button>
</form>

@if (Model.Message is not null)
{
    <p role="status">@Model.Message</p>
}
```

2. Replace `InventoryReservation.Web/Pages/Index.cshtml.cs` with:

```csharp
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace InventoryReservation.Web.Pages;

public class IndexModel : PageModel
{
    public string ItemName { get; private set; } = "Keyboard";
    public int AvailableQuantity { get; private set; } = 5;
    public string? Message { get; private set; }

    [BindProperty]
    public int? Quantity { get; set; }

    public IActionResult OnPost()
    {
        if (ModelState.IsValid && Quantity is int quantity)
        {
            Message = $"The server received {quantity}.";
        }
        else if (ModelState.IsValid)
        {
            ModelState.AddModelError(nameof(Quantity), "Enter a whole number.");
        }

        return Page();
    }
}
```

3. Run the website and submit `3`. Expect **The server received 3** and **Available: 5**. Clear the field and submit again. Expect **Enter a whole number**. In the Network panel, find the POST and inspect the submitted `Quantity` field.

A Unity button can call C# inside the same running game. Clicking this button sends an HTTP POST from the browser to the server. `[BindProperty]` tells Razor Pages to turn the submitted field into a C# value. Returning `Page()` renders the result. This lesson checks that handoff before changing any stock.

## Lesson 4 — Put the stock rule in a C# method

1. Create `InventoryReservation.Web/Reservations`. Inside it, create `ReservationRules.cs`:

```csharp
namespace InventoryReservation.Web.Reservations;

public static class ReservationRules
{
    public static string? GetError(int availableQuantity, int requestedQuantity)
    {
        if (requestedQuantity <= 0)
        {
            return "Enter a positive whole number.";
        }

        if (requestedQuantity > availableQuantity)
        {
            return $"Only {availableQuantity} units are available.";
        }

        return null;
    }
}
```

2. Add `using InventoryReservation.Web.Reservations;` to the top of `Pages/Index.cshtml.cs`. Inside `OnPost`, replace the line beginning `Message =` with:

```csharp
var error = ReservationRules.GetError(AvailableQuantity, quantity);
if (error is not null)
{
    ModelState.AddModelError(nameof(Quantity), error);
}
else
{
    Message = $"Valid request for {quantity}.";
}
```

3. Run the website. Enter `3`, `0`, and `6`. Expect **Valid request for 3**, **Enter a positive whole number**, and **Only 5 units are available**. Entering exactly `5` should be valid.

The page converts input into an integer. The rule decides what that integer is allowed to do. Keeping the rule in plain C# will let you test it without a browser.

## Lesson 5 — Create a SQLite database and read the item

1. From the course folder, run:

```powershell
Set-Location .\InventoryReservation.Web
dotnet add package Microsoft.EntityFrameworkCore.Sqlite --version 10.0.15
dotnet add package Microsoft.EntityFrameworkCore.Design --version 10.0.15
dotnet new tool-manifest
dotnet tool install dotnet-ef --version 10.0.15
```

The tool manifest lets someone else install the same EF tool using `dotnet tool restore`. [Microsoft EF Core CLI guide](https://learn.microsoft.com/en-us/ef/core/cli/dotnet)

2. Create `InventoryReservation.Web/Data/InventoryItem.cs`:

```csharp
namespace InventoryReservation.Web.Data;

public class InventoryItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int AvailableQuantity { get; set; }
}
```

3. Create `InventoryReservation.Web/Data/Reservation.cs`:

```csharp
namespace InventoryReservation.Web.Data;

public class Reservation
{
    public int Id { get; set; }
    public int InventoryItemId { get; set; }
    public int Quantity { get; set; }
}
```

4. Create `InventoryReservation.Web/Data/InventoryDbContext.cs`:

```csharp
using Microsoft.EntityFrameworkCore;

namespace InventoryReservation.Web.Data;

public class InventoryDbContext : DbContext
{
    public const int DemoItemId = 1;

    public InventoryDbContext(DbContextOptions<InventoryDbContext> options)
        : base(options)
    {
    }

    public DbSet<InventoryItem> Items => Set<InventoryItem>();
    public DbSet<Reservation> Reservations => Set<Reservation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<InventoryItem>().HasData(new InventoryItem
        {
            Id = DemoItemId,
            Name = "Keyboard",
            AvailableQuantity = 5
        });

        modelBuilder.Entity<Reservation>()
            .HasOne<InventoryItem>()
            .WithMany()
            .HasForeignKey(reservation => reservation.InventoryItemId);
    }
}
```

5. In `InventoryReservation.Web/Program.cs`, add these imports at the top:

```csharp
using InventoryReservation.Web.Data;
using Microsoft.EntityFrameworkCore;
```

Directly after `builder.Services.AddRazorPages();`, add:

```csharp
var databasePath = Path.Combine(builder.Environment.ContentRootPath, "inventory.db");
builder.Services.AddDbContext<InventoryDbContext>(options =>
    options.UseSqlite(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
    {
        DataSource = databasePath
    }.ToString()));
```

6. In `Pages/Index.cshtml.cs`, add `using InventoryReservation.Web.Data;` and `using Microsoft.EntityFrameworkCore;`. Remove the sample-data `OnGet()` method from `IndexModel` and add this code. Razor Pages treats `OnGet()` and `OnGetAsync()` as the same default GET handler.

```csharp
private readonly InventoryDbContext _db;

public IndexModel(InventoryDbContext db)
{
    _db = db;
}

public Task OnGetAsync() => LoadItemAsync();

private async Task LoadItemAsync()
{
    var item = await _db.Items.AsNoTracking()
        .SingleAsync(item => item.Id == InventoryDbContext.DemoItemId);
    ItemName = item.Name;
    AvailableQuantity = item.AvailableQuantity;
}
```

Change `public IActionResult OnPost()` to `public async Task<IActionResult> OnPostAsync()`, and add `await LoadItemAsync();` as its first statement. Its validation and preview message stay in place for this exercise.

7. From `InventoryReservation.Web`, run:

```powershell
dotnet ef migrations add InitialInventory
dotnet ef database update
dotnet run
```

Expect a `Migrations` folder and an `inventory.db` file in the web project. On a fresh database, the page should show **Available: 5**.

A `DbContext` reads and writes database rows. The migration creates tables and inserts the example item once. ASP.NET Core supplies the context through the constructor, and `await` waits for the query result. Reading from SQLite first isolates setup issues before you write a reservation. [Microsoft EF Core migrations guide](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/)

## Lesson 6 — Save a reservation and show the new stock

1. Create `InventoryReservation.Web/Reservations/ReservationService.cs`:

```csharp
using InventoryReservation.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace InventoryReservation.Web.Reservations;

public class ReservationService(InventoryDbContext db)
{
    public async Task<string?> ReserveAsync(int quantity)
    {
        var item = await db.Items
            .SingleAsync(item => item.Id == InventoryDbContext.DemoItemId);

        var error = ReservationRules.GetError(item.AvailableQuantity, quantity);
        if (error is not null)
        {
            return error;
        }

        item.AvailableQuantity -= quantity;
        db.Reservations.Add(new Reservation
        {
            InventoryItemId = item.Id,
            Quantity = quantity
        });

        await db.SaveChangesAsync();
        return null;
    }
}
```

2. In `Program.cs`, add `using InventoryReservation.Web.Reservations;` at the top. Put this line just before `var app = builder.Build();`:

```csharp
builder.Services.AddScoped<ReservationService>();
```

3. Replace `Pages/Index.cshtml.cs` with:

```csharp
using InventoryReservation.Web.Data;
using InventoryReservation.Web.Reservations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace InventoryReservation.Web.Pages;

public class IndexModel(InventoryDbContext db, ReservationService reservations) : PageModel
{
    public string ItemName { get; private set; } = "";
    public int AvailableQuantity { get; private set; }

    [BindProperty]
    public int? Quantity { get; set; }

    public Task OnGetAsync() => LoadItemAsync();

    public async Task<IActionResult> OnPostAsync()
    {
        if (ModelState.IsValid && Quantity is int quantity)
        {
            var error = await reservations.ReserveAsync(quantity);
            if (error is null)
            {
                return RedirectToPage();
            }

            ModelState.AddModelError(nameof(Quantity), error);
        }
        else if (ModelState.IsValid)
        {
            ModelState.AddModelError(nameof(Quantity), "Enter a whole number.");
        }

        await LoadItemAsync();
        return Page();
    }

    private async Task LoadItemAsync()
    {
        var item = await db.Items.AsNoTracking()
            .SingleAsync(item => item.Id == InventoryDbContext.DemoItemId);
        ItemName = item.Name;
        AvailableQuantity = item.AvailableQuantity;
    }
}
```

4. In `Pages/Index.cshtml`, delete the `@if (Model.Message is not null)` block and its braces. Keep the form.
5. Run `dotnet run` from `InventoryReservation.Web`. With five available, reserve `3` and expect **Available: 2**. Check the Network panel for a redirect followed by a GET. Try `3` again and expect **Only 2 units are available**. Refresh after a successful submission or restart the app to confirm the saved stock.

`ReservationService` owns the operation. It reads current stock, checks the request, and saves the stock change and reservation row together. Redirecting after a successful POST gives the browser a GET to repeat on refresh. [Microsoft EF Core transactions guide](https://learn.microsoft.com/en-us/ef/core/saving/transactions)

## Lesson 7 — Protect the last unit

1. In `Data/InventoryDbContext.cs`, add this at the start of `OnModelCreating`:

```csharp
modelBuilder.Entity<InventoryItem>()
    .Property(item => item.AvailableQuantity)
    .IsConcurrencyToken();
```

2. In `Reservations/ReservationService.cs`, replace the final `await db.SaveChangesAsync();` and `return null;` with:

```csharp
try
{
    await db.SaveChangesAsync();
    return null;
}
catch (DbUpdateConcurrencyException)
{
    db.ChangeTracker.Clear();
    return "Stock changed. Check the available quantity and try again.";
}
```

3. From `InventoryReservation.Web`, run:

```powershell
dotnet ef migrations add CheckStockOnSave
dotnet ef database update
dotnet build
```

4. Confirm that an ordinary reservation still works. Lesson 8 includes a repeatable check for two requests that both read the same stock.

Two requests can both see one unit before either saves. The concurrency token makes EF Core check whether the quantity still matches what the request read. If it changed, EF Core rejects the stale save and the page reads the current quantity. Available quantity works as the token in this app because reservations only reduce it. [Microsoft EF Core concurrency guide](https://learn.microsoft.com/en-us/ef/core/saving/concurrency)

## Lesson 8 — Run tests and prepare the demo

1. From `InventoryReservation.Web`, go back to the course folder and create a test project:

```powershell
Set-Location ..
dotnet new xunit --name InventoryReservation.Tests --framework net10.0
dotnet add .\InventoryReservation.Tests\InventoryReservation.Tests.csproj reference .\InventoryReservation.Web\InventoryReservation.Web.csproj
```

2. Replace `InventoryReservation.Tests/UnitTest1.cs` with:

```csharp
using InventoryReservation.Web.Reservations;
using Xunit;

namespace InventoryReservation.Tests;

public class ReservationRuleTests
{
    [Theory]
    [InlineData(5, 3, null)]
    [InlineData(2, 2, null)]
    [InlineData(2, 3, "Only 2 units are available.")]
    [InlineData(5, 0, "Enter a positive whole number.")]
    [InlineData(5, -1, "Enter a positive whole number.")]
    public void ReturnsExpectedError(int available, int requested, string? expected)
    {
        Assert.Equal(expected, ReservationRules.GetError(available, requested));
    }
}
```

3. Create `InventoryReservation.Tests/ReservationServiceTests.cs`:

```csharp
using InventoryReservation.Web.Data;
using InventoryReservation.Web.Reservations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace InventoryReservation.Tests;

public class ReservationServiceTests
{
    [Fact]
    public async Task SavesOnlyTheAcceptedReservation()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = CreateOptions(connection);

        await using (var db = new InventoryDbContext(options))
        {
            await db.Database.MigrateAsync();
            var service = new ReservationService(db);

            Assert.Null(await service.ReserveAsync(3));
            Assert.Equal("Only 2 units are available.", await service.ReserveAsync(3));
        }

        await using var check = new InventoryDbContext(options);
        Assert.Equal(2, (await check.Items.SingleAsync()).AvailableQuantity);
        Assert.Equal(3, (await check.Reservations.SingleAsync()).Quantity);
    }

    [Fact]
    public async Task StaleRequestCannotReserveTheLastUnitTwice()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = CreateOptions(connection);

        await using var winner = new InventoryDbContext(options);
        await winner.Database.MigrateAsync();

        // Start this exercise with one available unit.
        var item = await winner.Items.SingleAsync();
        item.AvailableQuantity = 1;
        await winner.SaveChangesAsync();

        await using var stale = new InventoryDbContext(options);
        Assert.Equal(1, (await stale.Items.SingleAsync()).AvailableQuantity);

        Assert.Null(await new ReservationService(winner).ReserveAsync(1));
        Assert.Equal("Stock changed. Check the available quantity and try again.",
            await new ReservationService(stale).ReserveAsync(1));

        await using var check = new InventoryDbContext(options);
        Assert.Equal(0, (await check.Items.SingleAsync()).AvailableQuantity);
        Assert.Equal(1, (await check.Reservations.SingleAsync()).Quantity);
    }

    private static DbContextOptions<InventoryDbContext> CreateOptions(
        SqliteConnection connection)
    {
        return new DbContextOptionsBuilder<InventoryDbContext>()
            .UseSqlite(connection)
            .Options;
    }
}
```

4. Run this from the course folder. Expect **7 passed**.

```powershell
dotnet test .\InventoryReservation.Tests\InventoryReservation.Tests.csproj
```

The rule tests check C# in isolation. The service tests use SQLite with the same migrations as the app. An open in-memory connection gives each test its own database, and a second context in the last test represents a request holding an earlier stock value. The manual browser checks cover how errors and redirects appear to the user.

5. Create `README.md` in the course folder. Include the one-sentence project goal, the .NET 10 SDK requirement, and these commands for a copy that already contains your project files:

```powershell
Push-Location .\InventoryReservation.Web
dotnet tool restore
dotnet ef database update
dotnet run
# Press Ctrl+C after the demo.
Pop-Location
dotnet test .\InventoryReservation.Tests\InventoryReservation.Tests.csproj
```

6. Add the demo script to your README. On a fresh database, reserve `3` of `5`. Confirm `2` remain. Request `3` again and read the error. Restart and confirm `2` remain. The first time you run the demo, use a fresh copy without a previously used `inventory.db` file.
