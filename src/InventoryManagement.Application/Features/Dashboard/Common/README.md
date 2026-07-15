# Features/Dashboard/Common

Shared types scoped exclusively to the **Dashboard** feature slice.

Place here:
- `DashboardSummaryDto` — aggregated KPI snapshot (total products, low-stock count, recent transactions, etc.)
- `StockAlertDto` — individual low-stock alert entry
- `DashboardErrors` — static class of typed `Error` constants for dashboard-specific failures

Dashboard queries are read-only aggregations. No commands belong in this slice.

Do **not** place cross-feature types here. Types needed by more than one feature belong in `Application/Common/` or `Application/Contracts/`.
