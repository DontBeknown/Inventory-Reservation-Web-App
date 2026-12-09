# Stockroom web app architecture

Build a portfolio app that shows how stockroom staff track physical stock, reserve items for employees, and record pickups. This proposed design is sized for one developer. A future contributor can find the page, rules, and tests for a workflow in predictable places.

Read [REQUIREMENT.md](./REQUIREMENT.md) for the pilot scope and acceptance tests, and [CONTEXT.md](./CONTEXT.md) for stockroom terminology.

## Architecture at a glance

```mermaid
flowchart LR
    Staff[Stockroom staff] --> Pages[Razor Pages]
    Pages --> Inventory[C# inventory services]
    Pages --> Identity[ASP.NET Core Identity]
    Inventory --> Data[EF Core with Npgsql]
    Identity --> Data
    Data --> DB[(PostgreSQL)]
```

Razor Pages handles browser requests, forms, and staff sign-in. Page handlers call C# services for catalog, reservation, and stock workflows. The services apply the business rules and use EF Core to read and write PostgreSQL. PostgreSQL enforces database constraints and commits related writes together. Identity stores staff accounts in a separate schema in the same database.

Start from a fresh project. The earlier demo was removed intentionally.

## Why C# and ASP.NET Core

C# gives the inventory rules a clear home. Typed inputs and outcomes make it explicit what a reservation, pickup, or stock adjustment requires and how the app reports success or a conflict. Services keep those rules together so they can be tested independently of the pages.

ASP.NET Core Razor Pages fits a stockroom app built around forms and tables. Each page can keep its markup beside the C# handler that loads data, validates submissions, and calls the inventory services. ASP.NET Core Identity handles staff sign-in, and authorization policies restrict access to stockroom pages.

## Why PostgreSQL

PostgreSQL lets the app lock an item row while it checks availability and saves a reservation. If two staff members try to reserve the last unit, the second request waits for the first to finish and then checks the updated availability. Staff can still reserve other items at the same time.

A transaction also lets the app close a reservation, reduce on-hand stock, and record the stock movement as one operation. Database constraints enforce rules such as unique SKUs and valid links between items and reservations.

## Frameworks and tools

| Area | Technology | Purpose |
| --- | --- | --- |
| Language and build | C# and .NET 10 SDK | Build, run, and publish the app. |
| Web | ASP.NET Core Razor Pages | Render pages, handle forms, validate input, and apply authorization. |
| UI | HTML, CSS, and bundled Bootstrap | Build labeled forms, navigation, and readable lists. |
| Data | EF Core 10, `Npgsql.EntityFrameworkCore.PostgreSQL`, and PostgreSQL | Query and store inventory, reservations, stock movements, and staff accounts. |
| Schema | `Microsoft.EntityFrameworkCore.Design` and local `dotnet-ef` tool | Create and apply EF Core migrations for the inventory and Identity schemas. |
| Accounts | ASP.NET Core Identity with `Microsoft.AspNetCore.Identity.EntityFrameworkCore` | Sign in provisioned staff and record their account IDs for audit. |
| Local services | Docker Compose | Start PostgreSQL for local development and review. |
| Tests | xUnit, `Microsoft.NET.Test.Sdk`, xUnit runner, and `Microsoft.AspNetCore.Mvc.Testing` | Run rule tests, database integration tests, and HTTP tests for protected forms and pages. |

The account proposal uses local Identity accounts so a reviewer can run the app without an external identity provider. Provision staff through setup and disable public self-registration. Require a `StockroomStaff` policy on all stockroom pages and derive the acting staff ID from the signed-in account. Apply authorization and form validation on the server and retain Razor Pages antiforgery checks. [Identity overview](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity?view=aspnetcore-10.0) · [Disable public registration](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/scaffold-identity?view=aspnetcore-10.0#disable-a-page)

## Database access

**Decision.** Use one ASP.NET Core web app with direct PostgreSQL access through EF Core. Razor Page handlers call C# services in the same process. Use one scoped EF Core context for inventory and Identity so both schemas share a migration history. Catalog, queue, history, and low-stock queries use the same balance definitions.

Give the running app a restricted PostgreSQL login for account and inventory operations. Use a separate login with schema permissions for migrations. Derive the acting staff ID from the authenticated server session and pass it to the stock command for audit history.

If a separate client needs an HTTP API later, ASP.NET Core endpoints can call these same C# services. The portfolio's current browser workflows use the Razor Page handlers.

## Where to make changes

Keep one web project and one test project. Group pages and app logic by workflow, and mirror that structure in tests. These are areas of code ownership. One person can build them in sequence, and future contributors can work on separate workflows without editing the same pages.

| Area | Proposed folders | Owns |
| --- | --- | --- |
| Catalog and low stock | `Pages/Catalog/`, `Pages/LowStock/`, `Catalog/` | Search by name or SKU, edit item details and reorder points, show balances, link to open reservations. |
| Reservations and pickup | `Pages/Reservations/`, `Reservations/` | Create reservations, show the pickup queue, and handle pickup, cancellation, and release. |
| Stock and history | `Pages/Stock/`, `Stock/` | Opening counts, receipts, shelf count corrections, history, and shared balance rules. |
| Persistence | `Data/`, `Migrations/` | EF Core context and mappings, shared transaction support, and database migrations. |
| Staff access | `Areas/Identity/`, `Program.cs` | Staff sign-in, authorization policies, and app configuration. |

The catalog setup form calls the opening-count command to save the item and its first history entry together. Reservation pages call the same write path as stock pages when a change affects a balance. The shared contracts are an item balance (`OnHand`, `Reserved`, `Available`, `Shortage`), reservation status, and command outcomes (`Saved`, `InvalidInput`, `Conflict`, `AlreadyClosed`). Define these once. Keep page form models in their feature folders. If contributions overlap, land shared contract or migration changes first and rebase dependent changes before merging.

## Data and business rules

| Record | Stores |
| --- | --- |
| `Item` | ID, unique SKU, name, shelf location, optional reorder point, on-hand quantity, and a stock revision. |
| `Reservation` | ID, item ID, requester name, positive quantity, UTC deadline, status, creator and creation time, and closer and closure time when closed. |
| `StockMovement` | Item ID, action, signed quantity change, acting staff ID, UTC timestamp, and reason, reference, or linked reservation as required by the action. |
| Identity account | Staff ID, sign-in details, and authorization membership. |

Use database constraints for unique SKUs, quantities, and relationships. Keep closed reservations and their final quantities. A new item with zero units still gets an opening movement. A receipt records a positive change. A shelf count records the difference between the new count and the prior on-hand quantity. A pickup records a negative change linked to its reservation.

- **Reserved** is the sum of quantities on open reservations for that item. **Available** is `max(0, OnHand - Reserved)`. **Shortage** is `max(0, Reserved - OnHand)`. Queries share these definitions and include a configured reorder point when `Available <= ReorderPoint`.
- A reservation starts **Open**. Once its deadline passes, the queue shows **Overdue** and the reservation stays open. Use a shared clock and a configured stockroom time zone for consistent deadline handling. Store the deadline in UTC and display it in stockroom time.
- **Picked up**, **Cancelled**, and **Released** are final states. A full pickup can happen after the deadline if on-hand stock covers that reservation. Pickup reduces on hand and closes the hold. Cancellation closes any open hold. Release requires an overdue hold. Both preserve on-hand stock.
- A shelf count below reserved stock saves the physical count and leaves the holds open. For example, a count of three with four units reserved gives zero available and a shortage of one. A new reservation for that item fails until units become available.

## How a reservation saves safely

1. The Razor Page posts the item, requester, quantity, and deadline. The server checks permissions and validates the fields.
2. The page calls the C# reservation service. The service opens a short EF Core transaction at PostgreSQL's read-committed isolation level and locks the item row with `SELECT ... FOR UPDATE`. After acquiring the lock, it reads the current stock and open reservations. All changes affecting an existing item's balance or reservations take the item lock before reading the state they will act on.
3. If enough units remain, the service saves the reservation and increments the stock revision in the same transaction. For pickup, it closes the reservation, updates on-hand stock, and records the stock movement together. Every successful stock or reservation change advances the revision.
4. If another request took the last unit, the service returns a conflict with current availability. If another request already closed the reservation, the page shows its final state. A repeated pickup cannot append another movement. Store a unique operation ID with each successful reservation or receipt. A retry with the same ID and inputs returns the saved outcome without creating a duplicate.

Carry the revision seen on the shelf count form into its submission. Once the service locks the item, compare that revision with the current one. If another action changed it, ask staff to review the latest balance before applying an absolute count. Refresh the catalog, queue, and worklist from saved data after a change. [EF Core transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions) · [PostgreSQL row locking](https://www.postgresql.org/docs/current/explicit-locking.html#LOCKING-ROWS)

## Build and verify in this order

| Step | Build | Verify against the requirements |
| --- | --- | --- |
| 1 | Set up the two projects, PostgreSQL, EF Core migrations, staff sign-in, and stockroom time zone. | The app connects to a fresh database. Unauthorized requests cannot change stock. |
| 2 | Build item setup, opening counts, item search, and history. | Two items stay independent. A zero opening count is recorded. Records survive an app restart. See AT-01 and AT-07. |
| 3 | Build reservation creation, the pickup queue, and close actions. | Test the last unit race, competing close actions, overdue display, and insufficient stock at pickup. See AT-02–06 and AT-09. |
| 4 | Add receipts, shelf count corrections, shortages, and the low-stock worklist. | Test the stale count form, shortage recovery, and crossing the reorder point in both directions. See AT-07, AT-08, and AT-10. |
| 5 | Walk through the portfolio demo and pilot setup. | Run the main flows with a keyboard and check visible labels and text errors. Seed a separate demo database with fictional staff and requester data. For pilot setup, enter verified counts and recreate confirmed open holds under normal reservation rules. See AT-11 and AT-12. |

Send overlapping form requests to the app backed by an isolated PostgreSQL test database. Each request uses its own EF Core context and database connection. Check the losing operation's response and the saved state after both attempts. Include a failed-write test to verify that the balance, reservation, and movement history stay consistent when a save fails.

## Run the portfolio demo locally

The planned quick start uses Docker Compose and the VS Code Dev Containers extension. Open the repository with **Dev Containers: Reopen in Container**, then run `bash scripts/dev.sh --demo` from the VS Code terminal. The command prepares the local demo database and prints the forwarded URL. ST-10 owns this entry point and its cold-start tests. [Implementation plan](./IMPLEMENTATION.md)

The manual setup uses a host .NET 10 SDK and Docker Compose. Put the complete copy-and-paste setup and demo sign-in instructions in the README when the app is built.

1. From the repository root, run `dotnet tool restore` and `dotnet dev-certs https --trust`.
2. Start PostgreSQL with `docker compose up -d`. Apply the EF Core migrations with `dotnet ef database update --project InventoryReservation.Web`. Follow the README to seed a demo database with fictional examples and a staff account.
3. Run `dotnet run --project InventoryReservation.Web`, open the HTTPS URL printed in the terminal, and sign in as the demo staff member. The README should also show how to run `dotnet test InventoryReservation.Tests`.

Make demo seeding opt-in and repeatable. It should create missing sample data on first run and preserve changes a reviewer makes on later runs. Document the Compose volume and how to start fresh with a separate demo database. A separate pilot database starts with verified physical counts and confirmed open holds.

Give reviewers a short walkthrough. Search for a sample item and reserve its last available unit. Check its balance on the low-stock worklist, then confirm pickup and open the item's stock history. Include a separate overdue reservation in the seed data so reviewers can try release without waiting.

## Cloud deployment proposal

The cloud design targets a **zero-cost portfolio demo**. Reviewers get an HTTPS link and a staff demo account with fictional data. Local review uses Docker Compose, and CI uses a disposable database.

```mermaid
flowchart LR
    Reviewer[Reviewer] -->|HTTPS| Web
    Web[Razor Pages and C# services on Render Free] -->|EF Core over TLS| DB[(Neon Free PostgreSQL)]
    GitHub[GitHub Actions release] -->|Deploy tested revision| Web
    GitHub -->|Apply migrations over TLS| DB
```

**Proposed hosting.** Run the ASP.NET Core app as one Render Free Docker web service. Razor Pages listens on Render's public service port. The app connects to Neon Free PostgreSQL over TLS with its restricted runtime login. Store the connection string in Render secrets. Data persists in Neon when the Render service sleeps or redeploys. [Render web services](https://render.com/docs/web-services) · [Neon plans](https://neon.com/docs/introduction/plans) · [Neon connection security](https://neon.com/docs/connect/connect-securely)

**Free-tier tradeoffs.** Render sleeps after 15 minutes without traffic and documents a wake-up of about one minute. Its filesystem is temporary, so a restart may also require reviewers to sign in again if cookie encryption keys are stored there. Run a small test deployment to check memory usage, cold start, and database connectivity. Keep Render on Free without a payment method and keep Neon on Free. Render may pause service or block new builds when limits are reached. Use standard GitHub-hosted runners and block paid Actions overages if the repo is private. [Render free tier limits](https://render.com/docs/free) · [GitHub Actions billing](https://docs.github.com/en/billing/concepts/product-billing/github-actions)

## CI/CD and manual releases

CI checks a code change. CD releases a checked change to the hosted demo. The Git remote is on GitHub, so the proposal uses GitHub Actions for both. [GitHub Actions deployments](https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/control-deployments)

| Trigger | What runs | Result |
| --- | --- | --- |
| Pull request and push to `main` | Restore and build .NET, start temporary PostgreSQL, apply EF Core migrations, then run unit and integration tests. Build and smoke-test the Razor Pages Docker image. | A failed build, migration, or test stops the release. CI uses only disposable test data and credentials. |
| Manual release from `main` | An owner clicks **Run workflow**. The job checks that CI passed for the exact commit, applies migrations to Neon, then tells Render to deploy that commit. | Merging starts CI. The hosted demo changes only after a manual release. |
| After deployment | Wait for readiness, sign in with a demo account, and confirm that the catalog loads from PostgreSQL. | Record the deployed Git commit and check results. The last-unit race runs in CI against disposable stock. |

### Release sequence

1. Run a separate GitHub Actions release workflow with `workflow_dispatch`. Restrict it to `main` and use a concurrency group for the hosted demo so a second release cannot interrupt migrations in progress. Disable Render auto-deploy. [GitHub deployment controls](https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/control-deployments)
2. Capture the selected Git commit and check that its required CI job passed. Use that commit for both migrations and deployment. Store the migration credential and Render deploy token in the release environment. Pull request CI uses test credentials. [GitHub Actions environments](https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments)
3. Apply pending EF Core migrations to Neon from GitHub Actions over a direct connection with TLS hostname verification. Use the migration login for this step and stop before deployment if a migration fails. Render's pre-deploy command requires a paid web service. [Render deployments](https://render.com/docs/deploys) · [Neon connection security](https://neon.com/docs/connect/connect-securely)
4. Send the tested Git commit to Render. The app connects with the runtime login. Wait for deploy status, then sign in with a demo account and verify that the catalog loads. Record the commit and deploy result. [Render deploy API](https://api-docs.render.com/reference/create-deploy)

### Recovery

Keep changes compatible with the previous app version while new and old versions can be active. For example, add a new database column before releasing the code that uses it, and remove an old column in a later release. If the new version fails after migration, redeploy the previous compatible app commit while leaving the new schema in place. Repair database problems with a follow-up migration. Use a separately tested restore procedure when data recovery is needed. [Render health checks](https://render.com/docs/health-checks)

The proposed implementation places CI in `.github/workflows/ci.yml` and the manual release in `.github/workflows/release.yml`. Test the same migrations in CI that a release applies to Neon.

## Planning review

Local review, a fresh start, Razor Pages with C# services and direct EF Core access to PostgreSQL, a zero-cost hosting budget, and manual releases are agreed. The Render and Neon layout is the proposed implementation. Confirm startup, sign-in, and data persistence on the free instance before relying on it for portfolio reviews.
