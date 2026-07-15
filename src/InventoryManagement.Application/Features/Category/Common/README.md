# Features/Category/Common

Shared types scoped exclusively to the **Category** feature slice.

Place here:
- `CategoryDto` — read model returned by category queries
- `CategorySummaryDto` — lightweight projection for dropdowns and list views
- `CategoryErrors` — static class of typed `Error` constants (`Category.NotFound`, `Category.DuplicateName`, etc.)

Do **not** place cross-feature types here. Types needed by more than one feature belong in `Application/Common/` or `Application/Contracts/`.
