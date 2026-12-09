# Stockroom pilot implementation plan

Build a staff-only web app for one stockroom. Staff can find an item, see its physical and available stock, hold it for an employee, and record what happens at pickup or at the shelf. The previous demo was intentionally removed. Start with a new app and a fresh PostgreSQL database.

## Start here

- Read the [approved pilot requirements](./REQUIREMENT.md) for scope and acceptance IDs, the [approved screen design](./DESIGN.md) for layouts and feedback, and the [stockroom glossary](./CONTEXT.md) for terms.
- Use the [proposed architecture](./ARCHITECHTURE.md) for project structure and persistence. The [testing plan](./TESTING.md) gives each ticket its fixtures, actions, and expected results.
- Use .NET 10, Razor Pages, Bootstrap, ASP.NET Core Identity, EF Core 10 with Npgsql, PostgreSQL via Docker Compose, and xUnit with HTTP integration tests. The pilot uses individual staff accounts and full pickup. Employee self-service, transfers, purchasing, automatic release, and demo reservation import are outside the pilot.

## Folder structure

| Path | What belongs there |
| --- | --- |
| `InventoryReservation.Web/Pages/{Catalog,LowStock,Reservations,Stock}/` | Razor views beside their `.cshtml.cs` page models. Keep shared navigation and layout in `Pages/Shared/`. |
| `InventoryReservation.Web/{Catalog,Reservations,Stock}/` | Each workflow's services, queries, input records, and typed outcomes. Reuse the balance and command contracts in `Stock/Contracts/`. |
| `InventoryReservation.Web/Data/` and `Migrations/` | EF Core entities, mappings, context, transaction support, and migration history. |
| `InventoryReservation.Web/Areas/Identity/`, `Demo/`, and `wwwroot/` | Staff sign-in, opt-in fictional demo setup, and static assets. `Program.cs` wires services and middleware. |
| `InventoryReservation.Tests/` | Test folders named for the workflow they cover. Put reusable PostgreSQL and HTTP setup in `Fixtures/`. |
| `.devcontainer/` and `scripts/` | VS Code workspace configuration and the local startup script. |
| `docs/`, `README.md`, and `.github/workflows/` | Project decisions and plans, setup instructions, and automated checks and releases. |

## Coding conventions

- Use four spaces, file-scoped C# namespaces that follow the project folders, PascalCase for types and members, and camelCase for parameters and locals. Match each public type to its filename. Enable nullable reference types and set shared formatting rules in the root `.editorconfig`.
- Keep page handlers focused on binding, authorization, calling a service, and rendering the result. Put stock rules and EF writes in workflow services. Use the common balance definitions and locked transaction helper for stock and reservation changes.
- Use the stockroom glossary in identifiers and UI copy. Give asynchronous operations an `Async` suffix and pass the request cancellation token through database calls. Use `TimeProvider` for deadlines and audit times. Persist timestamps in UTC and convert deadlines for display.
- Name xUnit tests for the action and expected outcome, such as `ReserveAsync_LastUnit_AllowsOneReservation`. Keep automated fixtures fictional and isolated. Run the ticket tests and then the full suite before reviewing a commit.

## Ticket order and file ownership

Paths below are relative to the repo root. Web and test paths in each ticket are relative to `InventoryReservation.Web/` and `InventoryReservation.Tests/`, respectively. Each ticket lands as one reviewable commit with its tests. Start parallel tickets from the same merged foundation commit and stage only the ticket's listed files.

| Ticket | Depends on | Example owner | Proposed commit |
| --- | --- | --- | --- |
| ST-01 App foundation and staff access | Start | Developer A | `feat: scaffold staff-only stockroom app` |
| ST-02 Inventory schema and shared rules | ST-01 | Developer B | `feat: add inventory persistence and balance rules` |
| ST-03 Catalog, opening counts, and low stock | ST-02 | Developer A | `feat: add catalog setup and low-stock worklist` |
| ST-04 Reservations and pickup queue | ST-02 | Developer B | `feat: add reservation and pickup workflows` |
| ST-05 Receipts, shelf counts, and history | ST-02 | Developer A after ST-03 | `feat: add stock receipts counts and history` |
| ST-06 Joined workflows and responsive review | ST-03, ST-04, ST-05 | Developer B | `feat: connect stockroom screens and verify workflows` |
| ST-07 Local demo and pilot setup | ST-06 | Developer A | `docs: add local demo and pilot setup workflow` |
| ST-08 CI and container smoke test | ST-02 | Developer B or infrastructure owner when free | `ci: verify stockroom builds against PostgreSQL` |
| ST-09 Optional hosted portfolio demo | ST-07, ST-08 and hosting confirmation | Release owner | `ci: add manual portfolio demo release` |
| ST-10 VS Code Dev Container and one-command demo | ST-07 | Developer A or environment owner | `chore: add VS Code dev container and demo startup` |

After ST-02, one developer can build Catalog and Stock while the other builds Reservations. Those three tickets own separate folders and can merge in any order. ST-08 can run during that work. ST-06 owns cross-feature links and shared UI edits after the feature branches merge. Only the owner of ST-02 edits EF mappings, the migration snapshot, or migrations during the parallel phase. If a feature discovers a shared contract or schema gap, land a prerequisite fix by that owner and rebase affected branches before continuing.

### ST-01 App foundation and staff access

**Owns** root solution, tool manifest, `.gitignore`, `.editorconfig`, `compose.yml`, both project files, web `Program.cs`, app settings, base layout and styles, `Areas/Identity/`, `Data/StockroomDbContext.cs`, initial Identity migration, and test `Access/` and `Fixtures/`. ST-02 extends the context and adds the next migration after this ticket lands.

1. Scaffold web and test projects. Configure local PostgreSQL, the scoped Identity EF context, and a fresh isolated database per integration fixture or test group. Use test-only credentials and a configuration override for the test database.
2. Add staff provisioning through local setup and the `StockroomStaff` policy. Apply it to the whole stockroom area, including direct form posts. Keep sign-in accessible, disable public registration, and preserve antiforgery checks. Derive audit staff IDs from the authenticated account.
3. Establish the shell, authenticated landing page, configuration for the stockroom time zone, shared `TimeProvider`, and the stylesheet tokens specified in the design. Give the shell a useful landing screen before Catalog exists.

**Done** A fresh database migrates, provisioned staff can sign in, guests and accounts without the policy are denied, and the test host uses disposable PostgreSQL. Run T01.

**Revert** Revert after dependent commits. Keep applied schema and account data when rolling back a shared environment. Test initial migration replay on a disposable database.

### ST-02 Inventory schema and shared rules

**Owns** web `Data/`, inventory `Migrations/`, `Program.cs` shared registration, `Stock/Contracts/`, and test `Persistence/`. ST-01 finishes these shared files before ST-02 begins.

1. Map items, reservations, stock movements, and successful operation IDs with their saved inputs and outcomes. Add constraints for unique SKU, relationships, positive reservation quantities, and nonnegative on-hand and optional reorder point. Persist UTC timestamps, staff IDs, and the per-item stock revision. Add any EF query mappings needed for the shared balance query.
2. Publish these proposed contracts for the feature branches. Use consistent ID types across the models and routes.

   | Contract | Shared behavior |
   | --- | --- |
   | `ItemBalance(OnHand, Reserved, Available, Shortage)` | Shared read logic for item, queue, and worklist. Reserved sums open holds. Available and Shortage clamp at zero. |
   | `ReservationStatus` | `Open`, `PickedUp`, `Cancelled`, `Released`. Overdue is derived from `Open` and `now > deadline`. |
   | Command outcome | `Saved`, `InvalidInput`, `Conflict`, `AlreadyClosed`. Carry field errors, current balance or revision, or current final status where applicable. |
   | Item write helper | Open a read-committed transaction, lock the item row, then read current state using that transaction. Commit all successful changes together. Rejected operations leave stock records and revision untouched. |
   | Inventory workflow registration | Register the scoped context and shared services here. Each feature owns a single registration extension in its folder. ST-06 hooks those extensions into `Program.cs`. |

3. Establish the shared route contract: item detail `/Catalog/Details?id={itemId}`, queue `/Reservations/Index` with optional `itemId` filter, reservation detail `/Reservations/Details?id={reservationId}`, create hold `/Reservations/Create?itemId={itemId}`, and `/Stock/Receive`, `/Stock/Count`, `/Stock/History` with `itemId`. Resolve invalid or missing records without making changes.
4. Add any fixture hooks necessary to test overlapping writes, failed saves, and fixed clocks. Each feature can supply a test-only host customization registering its extension until ST-06. The rule and persistence tests run against ST-02 by itself.

**Done** A new PostgreSQL database migrates through Identity and inventory in order. The shared balance, deadline, locking, and transaction tests pass. Run T02.

**Revert** Revert dependent code first. Use the previous app with a compatible schema or correct the schema with a follow-up migration. Exercise migration replay on disposable data.

### ST-03 Catalog, opening counts, and low stock

**Owns** web `Catalog/`, `Pages/Catalog/`, and `Pages/LowStock/`, and test `Catalog/`. Consumes ST-02 contracts. Uses feature registration in its tests.

1. Implement an opening-count command in `Catalog/` that saves the item and its opening movement in one transaction. Call it from the item setup form. Capture the verified count, staff ID, and time, including when the count is zero.
2. Implement item details and editing of SKU, name, shelf location, and optional reorder point. Validate on the server. Search by name or SKU, show shared balances, and retain search when returning from details.
3. Query the low-stock worklist from saved balances using `Available <= ReorderPoint` for configured thresholds. Add item links within this ticket. ST-06 adds links that lead to other feature folders.

**Done** Two items remain independent. Opening movements and item details survive a restart, duplicate SKUs fail cleanly, and the worklist updates when a threshold is crossed. Run T03.

**Revert** Remove dependent links from ST-06 first. Keep items and their opening movements in shared databases.

### ST-04 Reservations and pickup queue

**Owns** web `Reservations/` and `Pages/Reservations/`, and test `Reservations/`. Consumes ST-02 contracts. Test with items and stock seeded through the fixture until the other features merge.

1. Create reservations with a named requester, positive whole quantity, and a valid deadline in stockroom local time. Save UTC. Under the item lock, check current availability, save the open hold, and advance the revision. Persist a successful operation ID and replay the saved result for identical inputs. Reject an ID reused with changed inputs. A conflict shows current availability and preserves the submitted fields.
   Staff may enter a deadline that has already passed. If the reservation passes normal validation, save it as open, show it immediately in Overdue, and count its units as reserved.
2. Implement Overdue above Upcoming, search across both groups, an item filter, sortable computer rows, and the Closed view with closer and closure time. Keep empty and no-match messages distinct. At the exact deadline the reservation is Upcoming. An overdue reservation still counts as reserved.
3. Implement full pickup, cancellation, and release using the shared lock. Full pickup requires enough on hand for that reservation, reduces on hand, and writes the linked stock movement. Cancellation works for any open hold. Release requires an overdue open hold. Both preserve on hand. Close the hold, save its audit fields, and advance the revision in the same transaction. Competing close requests show the winning status and make no duplicate change.

**Done** Reservation balances, time and lifecycle tests pass, including immediate Overdue display when a past deadline is entered. Overlapping HTTP requests against PostgreSQL prove the last-unit and close-once rules. Run T04.

**Revert** Remove ST-06 entry points before reverting this feature. Preserve existing reservations and pickup history. Roll back a live app only to a version that can still account for saved open holds.

### ST-05 Receipts, shelf counts, and history

**Owns** web `Stock/` except `Stock/Contracts/`, and `Pages/Stock/`, plus test `Stock/`. Consumes ST-02 contracts. Test with seeded items and holds.

1. Record a receipt with a positive whole quantity and a reason or reference. Under the item lock, update on hand, append the movement, advance the revision, and save the operation ID together. Replay identical successful submissions. Reject changed inputs using an already saved ID.
2. Record a nonnegative whole shelf count with a reason. Carry the displayed revision into the post and compare it after taking the lock. A stale form shows current stock and requires review before another submission. A fresh count saves the difference from prior on hand and keeps all open holds.
3. Display dated stock history with signed change, acting staff, and reason or linked reservation. Include zero opening counts. ST-06 connects history entries to reservation detail.

**Done** Receipt retry, shortage, stale count, history, restart, and failed-save cases pass. Run T05.

**Revert** Remove ST-06 entry points first. Preserve the stock movements and balances already recorded. Review affected workflows before service resumes.

### ST-06 Joined workflows and responsive review

**Owns** web `Program.cs`, `Pages/Index.cshtml*`, `Pages/Shared/`, `wwwroot/css/site.css`, and cross-feature link changes to the merged pages, plus test `Workflows/`. Assign a single integration owner and merge the feature tickets before touching their pages.

1. Register the three feature extensions, make Catalog the signed-in default, and wire Catalog, Pickup queue, and Low-stock navigation. Connect item actions to forms and history, low-stock entries to item-filtered open reservations, and movement references back to the matching reservation.
2. Walk the workflows as staff at the counter and at the shelf. Apply the approved design tokens, readable stacked rows, labeled forms, focus styling, and text status indicators. Preserve relevant search and filter context on return.
3. Check authorization and data effects through the integrated HTTP flows and run the regression and manual layout checks in T06.

**Done** All three independently tested features work together through normal app navigation at the target widths. Rollback leaves the previous buildable state and the database intact.

**Revert** Revert ST-06 before removing any of its feature tickets. Staff may temporarily lose their navigation entry points while using the previous compatible app.

### ST-07 Local demo and pilot setup

**Owns** root `README.md` and `docs/PILOT-SETUP.md`, web `Demo/` and its setup entry point in `Program.cs`, and test `Demo/`. Coordinate with ST-06 before editing startup.

1. Add opt-in, repeatable fictional demo setup. Seed missing examples and an overdue reservation without overwriting changes from a prior run. Document tool restore, Compose, migrations, sign-in, tests, and use of a separate demo database.
2. Document pilot opening counts, reconciliation of confirmed open holds with their original deadlines, handling promises that exceed the verified count, and the sign-off record. Record unfulfilled requests and shelf count discrepancies using the requirements' definitions and agree on the baseline before setting targets.
3. Walk the reviewer scenario from last-unit reservation to low stock, pickup, stock history, and a separate overdue release. Rehearse pilot setup in its own fresh database.

**Done** A new team member can run the demo and a tester can verify a clean pilot setup independently. Run T07.

**Revert** Remove the setup entry point and docs with the commit. Demo data stays in its isolated database and can be discarded separately. Keep pilot records.

### ST-08 CI and container smoke test

**Owns** root `.github/workflows/ci.yml`, `Dockerfile`, and `.dockerignore`. Coordinate the command names with ST-01 and ST-02. This ticket does not edit app code or require demo credentials.

1. On pull requests and pushes to `main`, restore tools and packages, build, migrate a disposable PostgreSQL database, and run xUnit. Build the web image and smoke-test its startup against PostgreSQL.
2. Publish a check on the tested commit. Keep test credentials isolated from deployment secrets. Run T08.

**Done** CI catches build, migration, test, and image startup failures and succeeds on the healthy revision.

**Revert** Revert the CI commit and coordinate any required-check setting while restoring the previous workflow.

### ST-09 Optional hosted portfolio demo

**Owns** root `.github/workflows/release.yml` and `docs/HOSTED-DEMO.md`. Requires confirmation of the proposed Render Free and Neon Free setup. Verify current limits and exact-commit deployment support before relying on the provider behavior.

1. Document hosted demo provisioning, secrets, HTTPS, migration versus runtime database permissions, and free-tier limits. Use fictional data and a database separate from the pilot. Disable automatic deployment.
2. Add a manual release from `main` with one release at a time. Verify required CI for the exact commit. Apply its migrations over TLS, stop on migration failure, and deploy that commit. Check readiness and sign-in and record the deployed revision.
3. Test previous-version compatibility before a migration. Rehearse redeploying the previous compatible revision while leaving the schema in place. Test a database restore on a separate database if recovery requires it.

**Done** The release smoke checks and recovery rehearsal pass in the hosted demo. Run T09. Local pilot acceptance can finish without this ticket.

**Revert** Disable manual releases if needed, redeploy a previously verified compatible commit, and repair schema with a reviewed forward migration where necessary. A Git revert alone leaves deployed data and migrations in place.

### ST-10 VS Code Dev Container and one-command demo

**Owns** `.devcontainer/devcontainer.json`, `.devcontainer/compose.devcontainer.yml`, `scripts/dev.sh`, the shell-script line-ending rule in `.gitattributes`, and the Dev Container section of `README.md`. Start after ST-07 lands. Reuse ST-01's `compose.yml` and ST-07's demo seed entry point. ST-08 and ST-09 own their own workflows and Docker files.

1. Configure VS Code to open a Compose workspace with the .NET 10 SDK and the C# extension. Add a workspace service in the Compose override, mount the repo, connect to the existing PostgreSQL service over the Compose network, and forward app port 5080 to the host. The host needs Docker with Compose, VS Code, and its Dev Containers extension. [VS Code Dev Containers setup](https://code.visualstudio.com/docs/devcontainers/create-dev-container)
2. In the reopened container, the only startup command is `bash scripts/dev.sh --demo`. Have it verify that the connection points to the dedicated local demo database, wait for PostgreSQL with a bounded timeout, restore tools and dependencies, apply pending migrations, run the existing opt-in demo seed, and start the app in the foreground. Print the forwarded URL and where to find the fictional sign-in credentials. Use local forwarded HTTP for this development profile.
3. Stop on the first setup failure, print the failed step, and exit nonzero. A rerun uses pending migrations and the repeatable seed without overwriting edited data. Keep demo credentials and database settings separate from pilot and hosted settings. Document the first VS Code reopen, one command, sign-in, and how to stop the app without deleting the PostgreSQL volume. Keep the ST-07 manual setup available for fallback.

**Done** A fresh clone opens in VS Code and reaches a usable signed-in catalog with one terminal command after reopening in the container. The host can do this without the .NET SDK. Startup, rerun, and failure cases pass T10.

**Revert** Revert the Dev Container and startup-script commit. Use the ST-07 manual setup. Preserve the demo volume.

## Open decisions

- **Pilot account owner and stockroom time zone.** The plan assumes provisioned staff share the approved stockroom operations. Before pilot setup, name the person who provisions accounts and record the actual time zone. The app requires a configured zone and QA uses a fixed test zone.
- **Hosted demo.** Render and Neon are proposed. The release owner confirms the provider fit and current free-tier limits before ST-09.
