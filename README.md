# Inventory Reservation Web App

A staff member can check how many keyboards are available, reserve a quantity, and see the updated stock. The app rejects requests that exceed available stock and keeps accepted reservations in SQLite across restarts.

## Screenshot

![Inventory Reservation Web App showing the Keyboard item, zero available units, and the Reserve form](InventoryReservationWeb.png)

The screenshot shows the app after the stock has reached zero. A fresh database starts with five keyboards.

## How it works

The app uses C#, ASP.NET Core Razor Pages, Entity Framework Core, and SQLite. The home page reads the current stock from SQLite. When someone submits the form, `ReservationService` checks that the quantity is a positive whole number and fits the available stock. It saves the reservation and stock reduction together, then redirects to the home page to show the updated count.

Entity Framework Core checks that the stock count still matches the value the request read before saving. If two requests try to reserve the last unit, only one succeeds. The other gets a message to check the updated stock and try again.

## Run locally

Install the **.NET 10 SDK**, then open PowerShell in the project root and run:

```powershell
Push-Location .\InventoryReservation.Web
dotnet tool restore
dotnet ef database update
dotnet run
```

Open the localhost URL printed in the terminal. The migration creates and seeds `InventoryReservation.Web/inventory.db` for a fresh copy.

## Demo and expected results

Use a fresh copy for this demo so it starts with five keyboards.

1. Open the home page and confirm it shows **Available: 5**.
2. Enter **3** and select **Reserve**. The page reloads and shows **Available: 2**.
3. Request **3** again. The page shows **Only 2 units are available.** Stock stays at **2**.
4. Press **Ctrl+C** to stop the app, run `dotnet run` again, and reopen the page. It still shows **Available: 2**.

## Run the tests

After the demo, press **Ctrl+C** to stop the app. If you followed the setup commands above, return to the project root and run the tests:

```powershell
Pop-Location
dotnet test .\InventoryReservation.Tests\InventoryReservation.Tests.csproj
```

Expect **7 passing tests**. The xUnit suite covers quantity validation, saving accepted reservations, and preventing two requests from reserving the last unit. The service tests use in-memory SQLite.

The [classroom build guide](classroom-build-guide.md) walks through the implementation. Its [final lesson](classroom-build-guide.md#lesson-8--run-tests-and-prepare-the-demo) covers the tests and demo.
