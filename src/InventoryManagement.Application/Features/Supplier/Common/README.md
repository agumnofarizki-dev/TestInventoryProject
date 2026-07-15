# Features/Supplier/Common

Shared types scoped exclusively to the **Supplier** feature slice.

Place here:
- `SupplierDto` — read model returned by supplier queries
- `SupplierSummaryDto` — lightweight projection for dropdowns and list views
- `SupplierErrors` — static class of typed `Error` constants (`Supplier.NotFound`, `Supplier.DuplicateName`, etc.)

Do **not** place cross-feature types here. Types needed by more than one feature belong in `Application/Common/` or `Application/Contracts/`.
