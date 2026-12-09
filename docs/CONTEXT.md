# Stockroom

The stockroom holds physical items and tracks what staff can promise to employees and what employees have picked up.

## People and items

**Stockroom staff**

Authorized staff who operate the stockroom app and whose actions are recorded.

**Requester**

The employee for whom stockroom staff hold an item.

**Item**

A catalog entry with a unique SKU, a name, and a shelf location.

## Stock

**On hand**

The recorded physical quantity of an item in the stockroom.

**Reserved**

The total quantity held by an item's open reservations, including overdue reservations.

**Available**

On hand minus reserved, with a minimum of zero.

**Shortage**

The amount by which reserved units exceed on-hand units, with a minimum of zero.

**Reorder point**

An item's configured availability threshold. An item appears on the low-stock worklist when its available quantity reaches or falls below that threshold.

## Reservations

**Reservation**

A hold for a named requester, covering a quantity of one item and a pickup deadline.

**Overdue reservation**

An open reservation whose pickup deadline has passed, including a reservation created with a past deadline. Its units still count as reserved.

**Pickup**

The recorded collection of the reserved quantity by the requester.

**Cancellation**

The staff action that closes an open reservation and removes its hold.

**Release**

The staff action that closes an overdue reservation and removes its hold.
