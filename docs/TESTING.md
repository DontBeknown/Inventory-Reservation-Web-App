# Stockroom pilot testing plan

Use this plan to verify each commit in the [implementation plan](./IMPLEMENTATION.md) and to accept the joined pilot. The [pilot requirements](./REQUIREMENT.md) define AT-01 through AT-12. The [screen design](./DESIGN.md) defines the phone and computer checks.

## Setup and pass criteria

1. After ST-10, use **Dev Containers: Reopen in Container** and run `bash scripts/dev.sh --demo` for interactive demo checks. For automated tests and development before ST-10, use the .NET 10 SDK and Docker Compose. After ST-01, run these commands from the repo root against disposable PostgreSQL.

   ```powershell
   dotnet tool restore
   docker compose up -d
   dotnet ef database update --project InventoryReservation.Web
   dotnet test InventoryReservation.Tests
   ```

2. Provision staff accounts Alex and Bo and one account without the staff policy. Use fictional requester names and separate browser sessions for each staff member. Start each row with fresh data unless the row specifically calls for a restart or retry. For time cases, fix the stockroom zone to `Asia/Bangkok` and use a controllable clock in tests.
3. Read balance tuples below in this order: **on hand, reserved, available, shortage**. Check both the staff-facing result and the committed data where the case changes records. For rejected writes, compare balances, revisions, reservation rows, and movements before and after.
4. Use PostgreSQL for transactions and concurrency. For parallel cases, send overlapping HTTP requests with separate sessions, EF contexts, and connections. Use synchronization to hold the winning request's item lock until the other request is waiting for it. After both finish, inspect committed state using a third context. Repeat with the other action winning when both orders are valid.
5. For each ticket, run its named test class or area first, then the full suite before merging. For example, run `dotnet test InventoryReservation.Tests --filter FullyQualifiedName~Reservations` for ST-04. Add or update the test before implementing the behavior and confirm that it fails for the expected reason. For manual checks, record the tested commit, fixture or database, environment, case ID, result, and evidence. A failed release gate blocks sign-off until resolved.

## T01 App foundation and staff access

| Case | Setup and action | Expected result |
| --- | --- | --- |
| T01.1 Fresh start | Apply migrations to an empty PostgreSQL database. Provision Alex and sign in. Restart using the same database and sign in again. | App starts and recognizes Alex both times. Provisioning produces an individual staff account. |
| T01.2 Authorization | Visit a protected page and submit a protected form as a guest, then as the account without the staff policy. Try public registration. | Guest is asked to sign in. The nonstaff account is denied. No public account is created. |
| T01.3 Form protection | As Alex, send a protected form without a valid antiforgery token. | Request is rejected before it can make a change. |

T06 repeats access checks on real stock actions and checks audit attribution.

## T02 Inventory schema and shared rules

| Case | Setup and action | Expected result |
| --- | --- | --- |
| T02.1 Balances | Seed five on hand with three open units, including an overdue hold, and two closed units. Recalculate after setting on hand to two. | Starts at `(5,3,2,0)` and changes to `(2,3,0,1)`. Closed units are excluded in both. |
| T02.2 Deadline boundary | Store 10:00 Bangkok as 03:00 UTC. Read at 02:59:59, 03:00:00, and 03:00:01 UTC. | Local display is 10:00. Overdue is false, false, then true. The open hold remains reserved throughout. |
| T02.3 Constraints | Attempt duplicate SKU, negative on hand or reorder point, zero reservation quantity, and a reservation referencing an unknown item. | PostgreSQL rejects each invalid write. Zero on hand and a zero or absent reorder point are valid. |
| T02.4 Lock and rollback | Hold item A's write lock. Request a second lock on A, then write item B. Inject a failure before committing A. | The second writer to A waits. B can commit independently. A's failed write leaves its original records and revision intact. |

## T03 Catalog, opening counts, and low stock

| Case | Setup and action | Expected result |
| --- | --- | --- |
| T03.1 Opening counts and search | Alex creates Keyboard with five and Cable with zero. Search by each SKU and by name. Restart and repeat. | Correct item, shelf, and counts appear. Both items retain one opening movement with Alex and the recorded time, including Cable's zero movement. |
| T03.2 Validation and edit | Try a duplicate SKU, blank name or shelf, negative or fractional opening count, and negative or fractional reorder point. Then edit a valid item's descriptive fields and reorder point. | Invalid input shows field errors and creates no item or movement. Valid edits preserve on hand and movement history. |
| T03.3 Worklist boundaries | Set Keyboard's reorder point to two. In fixtures drive availability from three to two to one and back to three. Compare another item with an unset threshold and a third with a threshold of zero. | Keyboard stays out at three, appears at two and one, then leaves at three. The unset item stays out. The zero-threshold item appears at zero. |

## T04 Reservations and pickup queue

| Case | Setup and action | Expected result |
| --- | --- | --- |
| T04.1 Reserve and pick up | With five keyboards on hand, Alex reserves three for a named requester and Bo confirms full pickup. | Reservation yields `(5,3,2,0)`. Pickup yields `(2,0,2,0)`. One linked movement shows `-3`, Bo, and the time. Closed retains quantity three, Alex as creator, and Bo as closer. |
| T04.2 Validate forms | Try blank requester, missing or unparseable deadline, zero, fractional, or above-available quantity. Submit against an unknown item. | Invalid or missing data is reported. Fields stay visible where correction is possible. No reservation, movement, or revision change occurs. |
| T04.3 Queue and release | Seed two future and two overdue open holds, plus a closed hold. Search by requester, item, and ID. Sort the computer rows. Try release before and at the exact deadline, then just after. Try a no-match search and a fresh empty queue. | Overdue appears first. Search spans both open groups, sorting works within each group, and Closed shows final records. Early release is rejected. Late release closes the hold, clears its reserved units, preserves on hand, and records who and when. Empty and no-match messages differ. |
| T04.4 Cancel and overdue pickup | Cancel one upcoming hold and one overdue hold in separate fixtures. Confirm pickup on another overdue hold that has enough on hand. | Cancellation preserves on hand and removes the hold without a stock movement. Overdue pickup succeeds and writes one negative movement. Each record retains its final status. |
| T04.5 Pickup shortage | Seed `(3,4,0,1)` with one open hold for four. Try pickup. Separately split the four reserved units across holds for one and three, then collect the hold for one. | First pickup is rejected and preserves the hold and counts. Pickup of one succeeds when that hold is covered and leaves `(2,3,0,1)`. |
| T04.6 Last unit | Alex and Bo each request the only available unit with different operation IDs. | Exactly one hold commits. The other receives current availability zero. On hand stays one, reserved is one, and the revision advances once. |
| T04.7 Competing close | With one on hand and one overdue hold, race pickup and release. Repeat with duplicate pickup submissions. | One final status and one closer persist. A pickup winner has on hand zero and one pickup movement. A release winner has on hand one and no pickup movement. Reserved becomes zero. A losing response shows the saved status. |
| T04.8 Reservation retry | Send the same create operation twice with the same ID and values, then reuse the ID with a changed quantity. | Identical requests return the same saved reservation. The changed request is rejected. There is one reservation and one revision advance. |
| T04.9 Past deadline on creation | From five on hand, reserve two using a valid local deadline before the fixed clock. Then try to reserve four more units with a past deadline. | The first reservation saves as Open, immediately appears in Overdue with the entered local deadline, and leaves `(5,2,3,0)`. The second request is rejected and leaves stock and the queue unchanged. |
| T04.10 Pickup rollback | Inject a failure after pickup writes start and before commit. Read from a fresh context. | Reservation stays open. On hand and revision keep their original values. No close audit or pickup movement persists. |

## T05 Receipts, shelf counts, and history

| Case | Setup and action | Expected result |
| --- | --- | --- |
| T05.1 Receipt and persistence | With two on hand, Alex receives three using a reference. Restart against the same database and open history. | Five on hand remain. One receipt shows `+3`, Alex, the reference, and the saved time. |
| T05.2 Receipt validation and retry | Try zero, negative, fractional, and missing reason/reference. Submit one valid receipt twice with the same ID and fields. Reuse that ID with a changed value. | Invalid and mismatched retries make no change. The identical retry returns the saved outcome. On hand, revision, and history reflect one receipt. |
| T05.3 Shortage and recovery | Start at `(5,4,1,0)`. Record a reason and count three, then receive two. | Count yields `(3,4,0,1)` and a `-2` correction. Both stock writes retain the holds. Receipt yields `(5,4,1,0)` and clears the shortage. |
| T05.4 Count validation and stale form | Try a negative or fractional count and a blank reason. Open a valid count form while Bo receives units or changes a hold. Submit the old form, then review and submit a fresh count of zero. | Invalid values are rejected. The stale form shows the current balance and writes no correction. The reviewed zero count saves and records the actual signed difference from the prior balance. |
| T05.5 Atomic failure | Cause a save to fail after writes begin in separate receipt and correction runs. Open a new context and retry the receipt after removing the fault. | Each failed command leaves original balances, revision, reservation state, movements, and operation records intact. The receipt retry applies once. |
| T05.6 History | Seed opening count, receipt, correction, and pickup for one item plus a movement for another. Open history. | Only the selected item's dated entries appear. Signed amounts, staff, time, and reason or reservation ID match the saved operations. |

T04.5 and the actual new-reservation rejection during a shortage are checked again through the joined screens in T06.

## T06 Joined workflow and screen checks

| Case | Setup and action | Expected result |
| --- | --- | --- |
| T06.1 Catalog to pickup | Sign in, find a keyboard by SKU and name, reserve three of five, go through Pickup queue to collect, and follow stock history back to reservation detail. | Catalog opens first, the other item stays unchanged, balances match T04.1, and all links reach the matching item or reservation. Returning to a list keeps its relevant search and filters. |
| T06.2 Phone shelf count | At 375 CSS px, look up an item with four reserved, count three, try another reservation, then receive two. | Phone shows On hand 3, Reserved 4, Available 0, and Shortage 1. Another hold is rejected without a write. Receiving clears the shortage and allows one more unit to be reserved. |
| T06.3 Worklist | Set reorder point two and take availability from three to two through a reservation. Open its worklist queue link, then cancel the hold. | Item appears at two. Link shows open holds for that item. Cancellation returns availability to three and removes the item from the worklist. |
| T06.4 Permissions and audit | Try direct stock posts as guest and nonstaff. As Alex, complete a valid form with an extra client-supplied acting staff ID for Bo. | Unauthorized posts perform no writes. The authorized action is attributed to Alex. |
| T06.5 Responsive and keyboard | Review at 375, 768, and 1440 CSS px with long names, IDs, validation errors, and enlarged text. Complete a reservation and pickup with the keyboard. | Labels and focus remain visible. Controls and errors stay reachable without page-wide horizontal scrolling. Overdue, Shortage, and errors use text. Phone actions are labeled and primary targets are about 44 CSS px. |
| T06.6 Conflicts | Through the UI, submit a stale reservation, a stale count, and an already closed reservation from two sessions. | Reservation retains values and shows current availability. Count asks for review of current stock. Close shows the saved final state. |

## T07 Local demo and pilot setup

| Case | Setup and action | Expected result |
| --- | --- | --- |
| T07.1 New reviewer | Follow only the README against a fresh demo database. Walk through last-unit reservation, low stock, full pickup, movement history, and release of a separate overdue hold. Change one demo item then seed again. | Setup and every step work. Re-seeding preserves the edit and creates no duplicates. |
| T07.2 Clean pilot | In a separate fresh database, set up two items from verified counts and recreate only confirmed open holds. Include one hold whose original deadline has passed. Try a promise above available stock. Compare balances and history with the count sheet. | Opening records match the verified counts and include actor and time. Confirmed holds reconcile, including the past-due hold, which keeps its original deadline, appears in Overdue, and reserves its units. Excess promises fail and are escalated for staff resolution. No demo rows appear. |
| T07.3 Measures | Use a sample with one app-fulfillable request unfulfilled at pickup and one discrepancy out of four checked items. Recalculate using the same sample. | Record one unfulfilled request and a 25% discrepancy rate. Label the sample and measurement period. |

## T08 CI and container checks

| Case | Setup and action | Expected result |
| --- | --- | --- |
| T08.1 Healthy pipeline | Run CI for a draft change with expected passing checks. | Restore, build, fresh migration, xUnit and container startup pass on the checked commit. |
| T08.2 Failed gate | Use a temporary draft revision with a failing test or migration in isolation. | CI records a failure for that revision. The failure cannot qualify the commit for release. Only disposable test credentials are available to the job. |

## T09 Optional hosted demo checks

| Case | Setup and action | Expected result |
| --- | --- | --- |
| T09.1 Release controls | In demo staging, try an unverified revision and simulate migration failure. Then manually release a verified revision from main. | Invalid releases stop before deployment. The valid release deploys and records the checked commit. A normal merge runs CI only. |
| T09.2 Smoke and persistence | Sign in over HTTPS, load seeded catalog, restart or wake the app, and sign in again if needed. | Staff access and catalog work over HTTPS. PostgreSQL retains the same records. Record observed wake and sign-in behavior. |
| T09.3 Recovery | After a compatible schema addition, redeploy the previous tested app in the demo environment. | Previous app can sign in and load data on the newer schema. Record recovery time and whether a repair or tested restore is needed. |

## T10 VS Code Dev Container and one-command startup

| Case | Setup and action | Expected result |
| --- | --- | --- |
| T10.1 Fresh clone | On a machine with Docker Compose, VS Code, and Dev Containers but without the host .NET SDK, use a fresh clone and a new demo volume. Reopen in Container and run `bash scripts/dev.sh --demo` once. Open the forwarded URL and sign in as the fictional staff member. | Dependencies restore, PostgreSQL becomes ready, migrations and seed run, and the Catalog loads. The terminal provides the URL. No second setup command or local certificate installation is required. |
| T10.2 Restart and rebuild | Edit one sample item. Stop the app, rebuild the Dev Container while retaining the demo volume, then rerun the same command. | App starts, the edit persists, and sample rows and accounts stay unique. |
| T10.3 Startup failure and retry | Make PostgreSQL unavailable in a disposable Dev Container environment, run the command, then restore the service and retry. Separately, point the startup configuration outside the designated demo database. | Unavailable or incorrect database configuration produces an actionable error and a nonzero exit before the app starts. The wrong target receives no migrations or seed writes. After restoring the local demo settings and database service, the command succeeds. |

## Acceptance traceability

| Requirement test | Evidence |
| --- | --- |
| AT-01 Catalog and item isolation | T03.1, T06.1 |
| AT-02 Full reservation and pickup | T04.1, T06.1 |
| AT-03 Overdue and release | T02.2, T04.3, T04.9 |
| AT-04 Cancellation and audit | T04.4 |
| AT-05 Last available unit | T04.6 |
| AT-06 Competing closes and atomic save | T04.7, T04.10 |
| AT-07 Receipt and restart | T05.1 |
| AT-08 Count, shortage, and recovery | T05.3, T05.5, T06.2 |
| AT-09 Pickup with insufficient on hand | T04.5 |
| AT-10 Low-stock threshold | T03.3, T06.3 |
| AT-11 Pilot opening data | T07.2 |
| AT-12 Access, validation, and keyboard | T01.2–3, T04.2, T06.4–5 |

Local pilot sign-off requires AT-01 through AT-12, the responsive checks, the setup rehearsal, T10, and a green CI run on the candidate commit. The release owner signs off T09 separately if a hosted portfolio demo is included.
