// ── Clock ─────────────────────────────────────────────────────────────────────
//
// This folder will contain:
//
//   DateTimeService.cs
//     Implements Application.Interfaces.IDateTime.
//     Delegates directly to the system clock:
//       public DateTime UtcNow       => DateTime.UtcNow;
//       public DateTimeOffset UtcNowOffset => DateTimeOffset.UtcNow;
//       public DateTime UtcToday     => DateTime.UtcNow.Date;
//
//     Registered as Singleton — stateless, no configuration required.
//     Tests substitute this with a fixed-clock stub so that timestamps
//     produced by command handlers are deterministic.
//
// No additional NuGet packages required.

namespace InventoryManagement.Infrastructure.Clock;
