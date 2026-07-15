# Features/Product/Common

Shared types scoped exclusively to the **Product** feature slice.

Place here:
- `ProductDto` — the primary read model returned by product queries
- `ProductSummaryDto` — a lightweight projection used in list queries
- `ProductErrors` — static class of typed `Error` constants (`Product.NotFound`, `Product.DuplicateSku`, etc.)

Do **not** place cross-feature types here. Types needed by more than one feature belong in `Application/Common/` or `Application/Contracts/`.
