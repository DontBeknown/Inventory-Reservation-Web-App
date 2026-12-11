# Stockroom

**The last keyboard is still on the shelf. Can you promise it to the next employee?**

A shelf count tells you what’s physically there. It takes a second record to know what’s already promised and whether someone actually picked it up. When those records live in separate places, two people can be promised the same unit, and a reorder can be missed even while stock is still on the shelf.

Stockroom is a web-based inventory ERP built for staff running a single stockroom. It keeps shelf locations, physical counts, reservations, and pickups together so staff can answer the next request with confidence.

[Run the local demo](docs/DEVELOPMENT.md#run-the-demo-in-a-vs-code-dev-container) · [Try the stockroom workflows](docs/DEVELOPMENT.md#try-the-stockroom-workflows) · [Documentation](#documentation)

## See how it works

Screenshots are from the running local demo and use fictional data.

### Find stock and see what you can promise

Search the catalog by item name or SKU and see where to find it. On-hand, reserved, and available quantities appear side by side, so staff can tell immediately how many units they can offer.

![Catalog showing shelf locations and stock balances for the demo keyboard and headset](docs/screenshots/catalog.png)

### Reserve an item for an employee

Enter the requester, quantity, and pickup deadline to hold stock. Reserving the last keyboard reduces its availability to zero. Its on-hand count stays at one until someone collects it.

![Reserve stock form with one keyboard entered for Avery Example](docs/screenshots/reserve-stock.png)

### Work through the pickup queue

Overdue holds appear first. Staff can open a reservation to confirm pickup, cancel it, or release an overdue hold. A confirmed pickup reduces the physical count. Releasing a hold frees the units for someone else.

![Pickup queue showing an overdue headset hold and an upcoming keyboard pickup](docs/screenshots/pickup-queue.png)

### Find items that need replenishment

The low-stock worklist flags items when available units reach or fall below their reorder point. The demo keyboard appears here while its last unit is reserved. Staff can follow the link to see which hold is tying up the stock.

![Low-stock worklist showing zero keyboards available, a reorder point of zero, and a link to open reservations](docs/screenshots/low-stock.png)

### Receive a delivery

Record the quantity received and a reason or delivery reference. The receipt adds units to the on-hand balance and creates a history entry staff can look up later.

![Receive stock form with six keyboards and a weekly delivery reference](docs/screenshots/receive-stock.png)

### Reconcile a shelf count

Enter what’s physically on the shelf and explain the difference. Stockroom adjusts the on-hand balance and flags a shortage if the count falls below the number of units already promised.

![Shelf count form showing five keyboards counted against six on hand](docs/screenshots/shelf-count.png)

### Trace a stock change

Open an item’s stock history to see what changed, when it happened, and who recorded it. Pickup entries link back to the reservation, and receipt and count entries show the reason staff entered.

![Keyboard stock history showing opening count, pickup, delivery, and shelf count correction](docs/screenshots/stock-history.png)

## Documentation

| Document | What it covers |
| --- | --- |
| [Development guide](docs/DEVELOPMENT.md) | Local setup, demo walkthrough, and test commands |
| [Requirements](docs/REQUIREMENT.md) | Pilot scope, staff workflows, and business rules |
| [Domain glossary](docs/CONTEXT.md) | Stock balances, reservation terms, and pickup status |
| [UX and design](docs/DESIGN.md) | Screen layouts and staff interactions |
| [Architecture](docs/ARCHITECHTURE.md) | Application structure, data ownership, and technology choices |
| [Implementation plan](docs/IMPLEMENTATION.md) | Build order and acceptance criteria |
| [Testing plan](docs/TESTING.md) | Automated coverage and manual checks |
| [Pilot setup](docs/PILOT-SETUP.md) | Staff accounts, item setup, and opening counts for a real stockroom |
| [Hosted demo setup](docs/HOSTED-DEMO.md) | Deploying a separate portfolio demo |
