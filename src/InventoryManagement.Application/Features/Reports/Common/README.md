# Features/Reports/Common

Shared types scoped exclusively to the **Reports** feature slice.

Place here:
- `InventoryReportDto` — full inventory valuation and movement report
- `LowStockReportDto` — products at or below their reorder threshold
- `TransactionSummaryDto` — aggregated stock-in / stock-out summary by period
- `ReportErrors` — static class of typed `Error` constants for report-specific failures

Reports are read-only aggregations. No commands belong in this slice.

Do **not** place cross-feature types here. Types needed by more than one feature belong in `Application/Common/` or `Application/Contracts/`.
