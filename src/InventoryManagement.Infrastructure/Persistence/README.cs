// ── Persistence ───────────────────────────────────────────────────────────────
//
// This folder bridges Infrastructure and the Persistence project.
//
// It will contain:
//
//   UnitOfWork.cs (if not already in InventoryManagement.Persistence)
//     Implements Application.Interfaces.IUnitOfWork.
//     Wraps the EF Core ApplicationDbContext.SaveChangesAsync() call so
//     that multiple repository writes can be committed atomically inside a
//     single command handler without the handler knowing about DbContext.
//
//   OutboxProcessor.cs (future)
//     A background service (IHostedService / BackgroundService) that polls
//     the OutboxMessage table, deserialises stored domain events, and publishes
//     them via MediatR — guaranteeing at-least-once delivery even if the
//     in-process publish in the handler fails after the DB commit.
//
// This folder does NOT reimplement EF Core DbContext configuration, entity
// mappings, or migrations — those remain in InventoryManagement.Persistence.

namespace InventoryManagement.Infrastructure.Persistence;
