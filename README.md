# UB.Web – Running Format v4

Changes in this patch:
- Product auto-generated ProductCode is treated as a preview until Save.
- Product Save can use Running Format reservation (`useRunningFormat=true`).
- Running number generation is serialized inside the Product Save transaction.
- SQL Server uses `UPDLOCK, HOLDLOCK` on `RunningFormat.MenuID=22`.
- MySQL/MariaDB uses `FOR UPDATE` on the same row.
- The running number is recalculated from committed Product codes while the lock is held.
- `IsReset=1` is cleared after a successful generated Product insert, matching the legacy ResetFlag behavior.
- If the user manually changes the generated ProductCode, the manually entered code is preserved and normal duplicate validation applies.
- RunningFormat `IsReset` remains `int?` because the legacy SQL Server column is INT 0/1.


Running Format v8 changes:
- Fixed Product running reset behavior during the real Save transaction.
- When RunningFormat.IsReset=1, the next generated ProductCode starts at 1 instead of scanning existing Product codes and continuing from the previous maximum.
- The reset flag is cleared only after the Product insert succeeds.


## CustomerZone
Implemented as Basic Master using the shared BasicMasterPage/Common Template.
Route: `/master/customer-zone`.
Database table: `CustomerZone`.
No custom business logic was added because no legacy CustomerZone source was provided; implementation uses the existing BasicMaster contract only.


Bank implemented as Specialized Master based on legacy frmBank/BankDAO.
