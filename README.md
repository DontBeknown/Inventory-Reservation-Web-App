# Stockroom

A staff-only inventory app for one stockroom. Staff can find an item and its shelf location, reserve units for an employee, confirm pickup, receive stock, record a shelf count, and review stock history and low stock.

## Run the demo in a VS Code Dev Container

Install Docker with a current Compose plugin, VS Code, and the [Dev Containers extension](https://code.visualstudio.com/docs/devcontainers/containers). Open the repository in VS Code and choose **Dev Containers: Reopen in Container** from the Command Palette. The container supplies the .NET SDK. If a manual app instance is running, stop it to free local port 5080.

Open a terminal in VS Code and run:

```bash
bash scripts/dev.sh --demo
```

Open [the forwarded app](http://localhost:5080) and sign in as `demo@stockroom.example` with the fictional password `Stockroom-demo!42`. The command waits for PostgreSQL, applies pending migrations, and prepares the sample data. Press **Ctrl+C** in the terminal to stop the app. Reopening or rebuilding the container preserves the demo database and your edits in its Compose volume. The container demo has its own PostgreSQL volume. The manual setup below uses the host's local Compose services.

## Run the local demo manually

Use the .NET 10 SDK with the latest servicing patch and Docker Compose. From the repository root in PowerShell:

```powershell
docker compose up -d --wait postgres
dotnet tool restore
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ConnectionStrings__Stockroom = 'Host=127.0.0.1;Port=5432;Database=stockroom_demo;Username=stockroom_local;Password=stockroom-local-only'
dotnet ef database update --project InventoryReservation.Web
dotnet run --project InventoryReservation.Web --no-build --no-launch-profile -- --setup-demo
dotnet dev-certs https --trust
dotnet run --project InventoryReservation.Web --no-build
```

Open [the local app](https://localhost:7080). Sign in as `demo@stockroom.example` with the fictional password `Stockroom-demo!42`. The setup creates the sample account and records on the first run. A later run keeps staff edits and closed reservations. The `stockroom_demo` database is separate from the default development database. The Compose volume preserves both when you stop PostgreSQL.

## Try the stockroom workflows

1. In Catalog, search for `DEMO-KBD`. Open **Demo keyboard** and reserve its last available unit for a fictional requester. Enter a pickup deadline in the displayed stockroom time zone.
2. Open **Low stock**. The keyboard appears at its reorder point of zero. Follow **Open reservations**, open the hold, and confirm pickup.
3. Open the keyboard’s **Stock history** from its item page. The pickup records a decrease of one and links to the closed reservation.
4. In **Pickup queue**, find the separate overdue hold for Morgan Example and choose **Release reservation**. Confirm the hold moved to **Closed** and the headset’s on-hand count stayed the same.

A rerun keeps earlier pickups and releases. To repeat the walkthrough, receive one unit into the keyboard or start another item with an opening count of one and a reorder point of zero. Create a new headset hold with a past pickup deadline to try release again.

## Run tests

```powershell
docker compose up -d --wait postgres-test
dotnet test InventoryReservation.slnx
```

Tests create and clean up their own disposable databases on port 55432. To use another disposable PostgreSQL server, set `STOCKROOM_TEST_POSTGRES` to an administrative connection that can create and drop test databases.

For a real stockroom, follow [pilot setup](docs/PILOT-SETUP.md). For build order and acceptance cases, see the [implementation plan](docs/IMPLEMENTATION.md) and the [testing plan](docs/TESTING.md).
