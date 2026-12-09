# Stockroom pilot UX and UI

Stockroom staff use the web app to find items, check what they can promise to employees, and record what happens to stock. The first pilot covers one stockroom. This approved design guides the proposed Razor Pages app.

## In scope

- Staff sign-in and navigation between the Catalog, Pickup queue, and Low-stock worklist.
- Item search and setup, verified opening counts, item details, and stock history.
- Reservations for a named requester, full pickup, cancellation, and staff release of overdue reservations.
- Receipts, shelf counts, shortage feedback, and reorder points.
- Screen hierarchy, responsive layouts, visual direction, and feedback for validation and concurrent changes.

See the [pilot requirements](./REQUIREMENT.md), [stockroom glossary](./CONTEXT.md), and [proposed architecture](./ARCHITECHTURE.md).

## Navigation

**Catalog is the default workspace after sign-in.** Staff start there to find an item by name or SKU, check its availability, and open it for reservation or stock actions. The Pickup queue and Low-stock worklist are other destinations in the app.

## Phone and computer layouts

**The pilot UI must fit phones and computers.** Staff need a clear path through the same stockroom tasks at either size. Phone layouts also support entering counts directly at the shelf.

Use persistent side navigation on a computer and a compact header with labeled navigation on a phone. Give the current destination a clear selected state. On a phone, let rows stack vertically and values wrap within the page. Keep search and filters when staff return from a detail page.

| Screen | Computer | Phone |
| --- | --- | --- |
| Catalog | Search by name or SKU above a table. Show item, SKU, shelf location, available, on hand, reserved, and shortage when present. Keep **Add item** near the page heading. | Show search first. Each stacked row leads with item name and available quantity. Group the SKU, shelf location, and other balances below. Put shortage text beside the balances. |
| Item details | Put item identity and shelf location above the balances. Keep **Reserve** near available quantity and group **Receive stock** and **Record shelf count** beside the stock details. Show stock history below. | Stack item identity, balances, actions, and history. Give **Record shelf count** a visible, labeled action that opens a single-column form. |
| Pickup queue | Show reservation ID, requester, item, quantity, deadline, and status in sortable rows. Open a reservation to review its details and close it. | Lead each entry with requester and status. Show item and quantity, deadline, and reservation ID on the next lines. Use the same detail page for actions. |
| Low-stock worklist | Show item, SKU, available quantity, and reorder point in a table. Link each item to its open reservations. | Show item and SKU first, followed by **Available** and **Reorder point** side by side when space allows. Keep the link to open reservations visible. |
| Sign-in and forms | Use a readable, bounded form width and place related item or reservation context beside the form when the page has room. | Stack labels, inputs, errors, and actions in one column. Use touch targets of about 44 CSS pixels for primary actions and let long names and IDs wrap. |

### Feedback and layout checks

- Keep entered values visible after a validation error. If another staff member took the last unit, show the current availability next to the quantity field. If another staff member already closed a reservation, show its final status.
- Show **Overdue** and **Shortage** in text. Explain that an overdue reservation still holds its quantity and that a shortage blocks new reservations until stock becomes available.
- Give each form visible labels, a clear primary action, and visible keyboard focus. Keep errors near the affected fields and confirmation next to the saved result.
- Review the implemented layouts at 375, 768, and 1440 CSS pixels. Walk through lookup and shelf count on a phone and reservation creation and pickup on a computer. Check that long names, IDs, error messages, and enlarged text fit without page-wide horizontal scrolling.

## Pickup queue

**Show overdue reservations first.** The default queue shows an **Overdue** group above **Upcoming** on both phone and computer. Show the deadline in stockroom local time. Keep the overdue hold open and its units reserved until staff pick it up, cancel it, or release it.

The queue searches both groups by requester, item, or reservation ID. A secondary **Closed** view provides access to picked up, cancelled, and released reservations, including who closed them and when. Use separate messages for an empty queue and a search with no matches.

Open a reservation to review its item, shelf location, requester, quantity, and deadline. **Confirm pickup** records the full pickup if the current on-hand count covers it. **Cancel reservation** closes an open hold. **Release reservation** is available after the deadline. Before closing a reservation, show the quantity and explain how the chosen action affects on-hand and reserved units. After saving, show the outcome and refreshed balances.

## Item and stock workflows

| Task | Interaction |
| --- | --- |
| Add or edit an item | Collect SKU, name, shelf location, and optional reorder point. Require a verified opening count when adding an item, including a count of zero. Link to the opening movement after saving. |
| Reserve stock | Show the selected item and its available quantity alongside the requester, quantity, and pickup deadline fields. Label the deadline with the stockroom time zone. On success, show the reservation ID and link to its queue detail. |
| Receive stock | Enter units received and a reason or reference. On success, show the new on-hand balance and link to the history entry. |
| View stock history | Show opening counts, receipts, count corrections, and pickups in date order with signed changes, staff member, and reason or linked reservation. Use stacked entries on narrow screens. |
| Review low stock | From a worklist entry, open its item or jump to open reservations for that item. Refresh availability after stock or reservation changes. |

### Shelf counts

**Staff can record shelf counts at the shelf.** On a phone or tablet, they can find the item in Catalog, open it, and submit the physical count and reason. The saved result shows the new on-hand quantity and any shortage. If another stock action changed the balance while the form was open, staff review the current balance before submitting the count again.

## Visual direction

**Use a light theme throughout.** Keep navigation, content, and forms light on both devices. Put emphasis on the item name, available quantity, and next action so staff can scan the same information at the counter and at the shelf.

### Design tokens

| Role | Foreground | Background | Contrast |
| --- | --- | --- | ---: |
| Main text | `#1E293B` | `#FFFFFF` | 14.63:1 |
| Secondary text on page canvas | `#475569` | `#F8FAFC` | 7.24:1 |
| Primary action | `#FFFFFF` | `#334155` | 10.35:1 |
| Active navigation | `#1D4ED8` | `#F1F5F9` | 6.12:1 |
| Overdue or low stock | `#92400E` | `#FFFBEB` | 6.84:1 |
| Shortage or error | `#991B1B` | `#FEF2F2` | 7.60:1 |
| Success | `#166534` | `#F0FDF4` | 6.81:1 |

- Use white work surfaces on a pale slate canvas. Separate rows and panels with thin dividers. Use a stronger outline such as `#64748B` where the boundary identifies an input. Use `#1D4ED8` for visible keyboard focus, with an offset where it borders a filled button.
- Use a system sans-serif with 16 px body text and compact 14 px desktop table text. Use tabular numerals for quantities and align comparable numbers in table columns. Keep page headings close to their tools and results.
- Use a spacing scale of 4, 8, 12, 16, 24, and 32 px. Start with 16 px phone gutters and 24–32 px computer gutters. Use flat surfaces and a consistent corner radius for controls.
- Use short, visible status labels. **Low stock** means the available quantity has reached the reorder point. **Shortage** means the on-hand quantity falls below the reserved quantity. Reserve motion for brief state changes and respect reduced-motion preferences.

## Design acceptance checks

| Scenario | Expected result |
| --- | --- |
| Sign in and find an item | Catalog opens first. Staff can find the same item by SKU or name on phone and computer and identify its shelf and available quantity. |
| Count at the shelf | Given four reserved units and a count of three, the phone shows **On hand 3**, **Reserved 4**, **Available 0**, and **Shortage 1** after save. Existing reservations stay open. |
| Find an overdue pickup | The reservation appears in the first queue group. Staff can confirm a full pickup when on hand covers the quantity, or release the hold. The final outcome is available in Closed. |
| Recover from a change | A stale shelf count shows the latest balance and asks for review. A failed reservation shows current availability and keeps the entered values. Competing close actions show the final saved status. |
| Review low stock | An item at its reorder point appears on the worklist with access to its open reservations. It leaves the list when availability rises above the point. |
