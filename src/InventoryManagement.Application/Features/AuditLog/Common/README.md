# Features/AuditLog/Common

Shared types scoped exclusively to the **AuditLog** feature slice.

Place here:
- `AuditLogDto` — read model returned by audit log queries
- `AuditLogSummaryDto` — lightweight projection for list views
- `AuditLogErrors` — static class of typed `Error` constants for audit log failures

Audit logs are append-only and immutable. No mutation commands belong in this slice — creation is handled internally by EF Core interceptors or domain event handlers.

Do **not** place cross-feature types here. Types needed by more than one feature belong in `Application/Common/` or `Application/Contracts/`.
