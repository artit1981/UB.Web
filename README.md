

## Important data-model note

`Admin_User.PrivilegeID` is treated as a permission-set identifier.
`Privilege` contains menu-level rows and is keyed by `(PrivilegeID, MenuID)`.
Therefore `AdminUser` intentionally does not expose a `Privilege` EF navigation;
joining it as a single-column FK would make EF generate shadow columns that do
not exist in the legacy SQL Server schema.

## v8 fix

`AuthenticationCookieService` writes `PrivilegeId` as a claim. The typed
`AuthenticationClaimTypes.PrivilegeId` constant uses `UB.PrivilegeId`.
`CurrentMenuPermissionService` now supports both names and then still resolves
permissions through `MenuService`; it does not grant any permission itself.
