# Internal stockroom web app requirements

| Document field | Value |
| --- | --- |
| Release | First stockroom pilot |
| Business scope | Approved on 9 December 2026 |
| Specification details | Supporting requirements for team review |
| Document purpose | Shared requirements for product review, design, implementation, and testing |

## 1. Purpose and scope

Stockroom staff need to know what is on the shelf, what they can promise to an employee, and what has already been picked up. The pilot covers one stockroom and a small set of frequently requested items.

| In scope | Outside the pilot |
| --- | --- |
| Searchable item catalog and shelf locations | Employee self-service |
| Staff-managed reservations, pickup, cancellation, and release | Multiple stockrooms and transfers |
| Receiving, shelf counts, shortage flags, and stock history | Purchase orders, supplier management, and automatic purchasing |
| Reorder points and a low-stock worklist | Automatic release after a pickup deadline |
| Pilot setup from verified physical counts | Import of demo reservation rows |

The current application reserves a single demo item. It stores the item and quantity for each reservation, reduces available stock when a reservation is saved, and prevents two requests from claiming the last unit. Its records do not identify the requester or show whether pickup occurred. The pilot extends this workflow to multiple items and tracks physical stock, open reservations, and pickups separately.

## 2. Actors and access

| Actor | Responsibilities |
| --- | --- |
| Stockroom staff | Set up catalog items and opening counts, create and close reservations, receive stock, record corrections, and review the worklists. |
| Requester | The employee for whom stock is held. Stockroom staff enter the reservation and confirm collection. |

**ACCESS-01.** The app shall restrict stockroom operations to authorized staff and attribute recorded actions to the acting staff member. The sign-in method and account setup are design decisions.

## 3. Web app flows

The view names describe what staff need to do. Design may combine or split views if the same actions and results remain accessible.

```mermaid
flowchart TD
    Staff["Stockroom staff"] --> Catalog["Catalog"]
    Staff --> Queue["Pickup queue"]
    Staff --> LowStock["Low-stock worklist"]
    Catalog --> Item["Find item by name or SKU"]
    LowStock --> Item
    Item --> Reserve["Enter requester, quantity, and deadline"]
    Reserve --> Validate{"Enough available stock?"}
    Validate -->|Yes| Queue
    Validate -->|No| Item
    Queue --> Open["Open reservation"]
    Open --> Pickup["Confirm pickup"]
    Open --> Cancel["Cancel reservation"]
    Open --> Overdue["Deadline passes: show overdue"]
    Overdue --> Pickup
    Overdue --> Cancel
    Overdue --> Release["Staff releases reservation"]
    Item --> Receive["Record receipt"]
    Item --> Count["Save physical count"]
    Receive --> Updated["Update stock and show history"]
    Count --> Updated
    Pickup --> Updated
    Cancel --> Updated
    Release --> Updated
```

| Flow | Staff steps | Result and exceptions |
| --- | --- | --- |
| WF-01 Set up an item | Enter the SKU, name, and shelf location. Enter the verified opening count. | The item becomes searchable and the opening count appears in history. An item with a count of zero can be tracked. |
| WF-02 Reserve stock | Find an item, review availability, enter the requester, quantity, and pickup deadline, then submit. | A successful reservation appears in the queue. A failed submission explains what to correct. |
| WF-03 Close a reservation | Find the reservation in the queue. Confirm pickup, cancel it, or release it if overdue. | Show the resulting status and counts. If another staff member already closed it, show the current status. |
| WF-04 Receive stock | Find the item, enter the units received and the reason or reference, then save. | On-hand stock increases and the receipt appears in history. |
| WF-05 Record a shelf count | Find the item, enter the physical count and reason, then save. | On-hand stock matches the count. Any resulting shortage appears with the item. |
| WF-06 Review low stock | Open the low-stock worklist, review available units and open reservations, and open an affected item. | Staff can see which items have reached their reorder points. |

## 4. Functional requirements

### 4.1 Catalog

| ID | Requirement |
| --- | --- |
| CAT-01 | The app shall support multiple items. Each item shall have a unique SKU, a name, and a shelf location. |
| CAT-02 | Staff shall be able to add an item and update its descriptive details and reorder point. Changes to on-hand stock shall use an opening count, receipt, pickup, or count correction. |
| CAT-03 | Staff shall be able to find an item by its name or SKU and view its shelf location, on-hand quantity, reserved quantity, available quantity, and any shortage. |
| CAT-04 | A stock action for one item shall affect only that item's stock and linked records. |

### 4.2 Reservations and pickup

| ID | Requirement |
| --- | --- |
| RES-01 | Stockroom staff shall be able to reserve a positive whole number of units of one item for a named requester and enter a pickup deadline. The app shall check availability when saving. |
| RES-02 | The pickup queue shall show the reservation ID, item, quantity, requester, pickup deadline, and current status. Overdue reservations shall be identifiable in the queue. |
| RES-03 | Staff shall be able to confirm pickup of the reserved quantity while the reservation is open, including after its deadline, if there are sufficient units on hand for that pickup. |
| RES-04 | Staff shall be able to cancel an open reservation or release an overdue reservation. Both actions close the reservation and recalculate available stock and any shortage. |
| RES-05 | When a deadline passes, the reservation shall appear overdue and remain open. Its quantity shall still count as reserved. |
| RES-06 | Closed reservations shall retain their final status and quantities for reference. The app shall record who closed the reservation and when. |
| RES-07 | The app shall prevent multiple successful requests from committing the same last unit. A repeated or competing close action shall affect stock at most once. |

### 4.3 Receiving, count corrections, and history

| ID | Requirement |
| --- | --- |
| STK-01 | Staff shall be able to record a positive whole number of units received and a reason or reference. Saving the receipt shall increase on-hand stock by that quantity. |
| STK-02 | Staff shall be able to record a nonnegative whole-number shelf count and a reason. Saving the correction shall set on-hand stock to that value and record the difference from the previous count. |
| STK-03 | When a count is lower than the reserved quantity, the app shall save the count, flag the shortage and its quantity, and keep existing reservations open. It shall block new reservations for the item until it has available units. |
| STK-04 | Staff shall be able to view an item's stock history. For each opening count, receipt, correction, or pickup, the history shall identify the item, action, quantity change, acting staff member, time, and reason or linked reservation. |
| STK-05 | When a stock action changes balances and creates related records, the app shall save the changes together. A failed operation shall leave no partial update. |

### 4.4 Reorder worklist

| ID | Requirement |
| --- | --- |
| LOW-01 | Staff shall be able to set a nonnegative whole-number reorder point for each item. |
| LOW-02 | The worklist shall show items with a configured reorder point whose available quantity is at or below it. For each item it shall show the SKU, name, available quantity, reorder point, and its open reservations or a link to them. |
| LOW-03 | After a stock or reservation change, the worklist shall reflect the updated availability. An item shall leave the list once its available quantity exceeds its reorder point. |

### 4.5 Pilot setup

| ID | Requirement |
| --- | --- |
| PIL-01 | Staff shall begin the pilot with a verified physical count for every pilot item. The opening count shall appear in the item's stock history with the staff member and time of entry. |
| PIL-02 | Staff shall recreate only reservations confirmed to be open. The pilot shall start without imported demo reservation rows. Recreated reservations shall follow the same availability rules as other new reservations. |

## 5. Business rules

### 5.1 Stock quantities

| Rule | Definition |
| --- | --- |
| BR-01 On hand | Recorded physical quantity in the stockroom. It cannot be negative. |
| BR-02 Reserved | Sum of quantities on open reservations for the item, including overdue reservations. |
| BR-03 Available | On hand minus reserved, with a minimum of zero. |
| BR-04 Shortage | Reserved minus on hand, with a minimum of zero. The flag clears once on hand covers reserved stock. |

### 5.2 Reservation lifecycle and effects

An **overdue reservation** is an open reservation whose pickup deadline has passed. Its units remain reserved. **Release** is the staff action that closes an overdue reservation and frees its units for other requests, subject to any remaining shortage.

| Current state | Event | Resulting state | Change to on hand | Change to reserved |
| --- | --- | --- | ---: | ---: |
| No reservation | Staff saves a valid reservation | Open | 0 | + quantity |
| Open | Pickup deadline passes | Open, shown as overdue | 0 | 0 |
| Open, including overdue | Staff confirms pickup | Picked up | − quantity | − quantity |
| Open, including overdue | Staff cancels the reservation | Cancelled | 0 | − quantity |
| Open and overdue | Staff releases the reservation | Released | 0 | − quantity |
| Picked up, cancelled, or released | Staff repeats a close action | Same final state | 0 | 0 |

**Example.** With five keyboards on hand, reserving three leaves five on hand, three reserved, and two available. Pickup leaves two on hand, zero reserved, and two available. If staff releases the reservation instead, the result is five on hand, zero reserved, and five available.

**Shortage example.** If staff count three keyboards while four are reserved, the app records three on hand, four reserved, zero available, and a shortage of one. It preserves the open reservations and declines any new request for that item.

## 6. Cross-cutting requirements

| ID | Requirement |
| --- | --- |
| SYS-01 Validation | The app shall validate staff permissions, required fields, quantities, and reservation state on the server before applying a change. Errors shall identify the field or explain why the action failed. |
| SYS-02 Concurrent changes | When saved data changes while a staff member is acting on it, the app shall base the outcome on current data. If an operation cannot be completed safely, the app shall show the current status or stock count and allow the staff member to review before retrying. |
| SYS-03 Persistence | Successfully saved catalog items, stock history, and reservations shall remain available after an application restart. |
| SYS-04 Time | Pickup deadlines shall be shown in the stockroom's local time. The app shall use the same time reference to determine whether a reservation is overdue. |
| SYS-05 Usability | Staff shall be able to complete the main flows with a keyboard. Form inputs shall have visible labels. Shortage, overdue, and error states shall have text indicators. |

## 7. Acceptance tests

| Test ID | Covers | Given / When / Then |
| --- | --- | --- |
| AT-01 | CAT-01–04, PIL-01 | Given two catalog items, when staff search by name or SKU and reserve one, then the correct item is found and only that item's counts change. The opening count appears in history. |
| AT-02 | RES-01–03, BR-01–03 | Given five keyboards on hand, when staff reserve three and later confirm pickup, then the counts change from 5 on hand, 3 reserved, 2 available to 2 on hand, 0 reserved, 2 available. |
| AT-03 | RES-02, RES-04–06, SYS-04 | Given an open reservation, when its local deadline passes, then the queue shows it as overdue and keeps the stock reserved. When staff release it, then it closes and the counts are recalculated. |
| AT-04 | RES-04, RES-06 | Given an open reservation, when staff cancel it, then on-hand stock stays the same and the reserved quantity is removed. The final status and acting staff member remain available. |
| AT-05 | RES-07, SYS-02 | Given one available unit, when two staff members try to reserve it at the same time, then one reservation succeeds and the other reports the updated stock. |
| AT-06 | RES-07, STK-05, SYS-02 | Given one overdue reservation, when pickup and release compete or an action is submitted twice, then one final outcome is recorded and stock reflects that outcome only once. |
| AT-07 | STK-01, STK-04, SYS-03 | Given two units on hand, when staff receive three and restart the app, then five remain on hand and the receipt history is still visible. |
| AT-08 | STK-02–05, BR-04 | Given four units reserved, when staff count three on the shelf, then stock shows 3 on hand, 4 reserved, 0 available, and a shortage of 1. A new reservation fails. Receiving two units clears the shortage and leaves one available. |
| AT-09 | RES-03, SYS-01 | Given an open reservation for four units and three on hand, when staff try to confirm pickup, then the app explains the shortage and preserves both stock and reservation state. |
| AT-10 | LOW-01–03 | Given a reorder point of two, when available stock reaches two, then the item appears in the worklist with its open reservations accessible. When available stock reaches three, then the item leaves the list. |
| AT-11 | PIL-01–02 | Given verified counts and confirmed open reservations, when staff start the pilot, then opening quantities and reservations reconcile and no demo reservation appears in the queue. |
| AT-12 | ACCESS-01, SYS-01, SYS-05 | Given an unauthorized user, when they try to submit a stock action, then the app rejects it and makes no change. An authorized staff member can complete a reservation using a keyboard and receives a text error for invalid data. |

## 8. Pilot measures

| Measure | How to evaluate |
| --- | --- |
| Requests that could not be fulfilled | Count requests the app showed as fulfillable but staff could not complete at pickup because physical stock was unavailable. |
| Shelf count discrepancy rate | Divide the number of checked items with a mismatch by the number of items checked. Use the same item sample when comparing periods. |

## 9. Items for design and pilot setup

- Confirm how staff accounts are provisioned and who can change item details and inventory settings.
- Confirm whether the pilot needs partial pickups or reservation quantity edits. The workflow specified here covers full pickup, cancellation, and release. Until a different policy is agreed, staff resolve shortages case by case.
- If verified opening counts cannot cover all existing promises, resolve the discrepancy with staff before recreating the affected reservations.
- Decide where and how staff will record the pilot measures. Agree on baseline results before setting numeric targets.

