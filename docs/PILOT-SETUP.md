# Prepare the first stockroom pilot

## Provision the pilot

1. Record the selected stockroom time zone and the staff account owner in the sign-off record. Use a named time zone such as `Asia/Bangkok`.
2. Provision an empty PostgreSQL database dedicated to the pilot. Give the migration account schema permissions and give the app a separate runtime connection with only the permissions required for account and inventory operations. Store connection strings and passwords through the environment or the host's secret store.
3. In a setup shell, set `ConnectionStrings__Stockroom` to the migration connection and `Stockroom__TimeZone` to the chosen time zone. Run `dotnet tool restore` and `dotnet ef database update --project InventoryReservation.Web`.
4. Set `ConnectionStrings__Stockroom` to the runtime connection. Set the `STOCKROOM_STAFF_PASSWORD` environment variable temporarily to the initial password for one staff member. Run `dotnet run --project InventoryReservation.Web --no-launch-profile -- --provision-staff staff@example.test`, substituting their individual account email. Clear the password from the setup shell afterwards. Repeat for each authorized staff member.
5. Start the app with the runtime connection and configured stockroom time zone. Verify that a provisioned staff member can sign in and that the new Catalog and queue are empty before entering pilot data.

## Reconcile opening inventory

1. Count physical units at each shelf with a named staff member. Record SKU, item name, shelf location, verified quantity, counter, and count time on the opening count sheet. Include items verified at zero.
2. Add each item to Catalog with its verified opening count. Compare the saved on-hand quantities and opening movements with the count sheet, including who recorded the movement and when.
3. Review each outstanding promise with staff. Recreate confirmed open holds with the requester, quantity, and **original pickup deadline** in stockroom local time. Past deadlines retain their date and appear in Overdue after save.
4. If a promise exceeds current availability, record the unresolved quantity and original deadline on the reconciliation sheet. Ask staff to resolve the physical count or promise with the requester. Enter the reconciled hold only after confirming it fits the available stock.
5. Compare on hand, reserved, available, shortage, and the open queue with both source sheets. Sign off on whom to contact for discrepancies before routine use begins.

## Record the baseline

| Measure | What to record |
| --- | --- |
| Requests the app showed as fulfillable that staff could not fulfill at pickup | Count each qualifying request once. Record the measurement dates, request or reservation references, and the result. |
| Shelf count discrepancy rate | Divide items whose physical count differs from the app by all items checked. Record the item sample, numerator, denominator, measurement dates, and percentage. Reuse the sample for comparisons. |

For a fictional baseline covering one shift, one app-fulfillable request missed at pickup gives a count of **1**. One differing shelf count among four checked items gives **1/4 = 25%**. Record the actual pilot baseline and agree on targets after reviewing it with staff.

## Sign-off record

Record the deployment commit, date and time zone, pilot account owner, counter and reviewer names, database environment, count-sheet and open-hold references, unresolved promises and owners, baseline dates and sample, and acceptance evidence from [the testing plan](TESTING.md). Keep the record with the stockroom's own setup materials.
