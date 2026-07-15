// ── CurrentUser ───────────────────────────────────────────────────────────────
//
// This folder will contain:
//
//   CurrentUserService.cs
//     Implements Application.Interfaces.ICurrentUser.
//     Reads identity claims from IHttpContextAccessor.HttpContext.User so that
//     the Application layer can access the authenticated user's identity without
//     taking a direct dependency on ASP.NET Core's HttpContext.
//
//     Claims read:
//       ClaimTypes.NameIdentifier → UserId  (Guid)
//       ClaimTypes.Name           → UserName
//       ClaimTypes.Email          → Email
//       ClaimTypes.Role           → Roles   (one entry per role claim)
//
//     Registered as Scoped — tied to the HTTP request lifetime so that the
//     claims reflect the user of the current request, not a previous one.
//
// IHttpContextAccessor is already available via
// Microsoft.AspNetCore.Http.Abstractions (referenced in the .csproj).
// Call services.AddHttpContextAccessor() in AddCurrentUser() to register it.

namespace InventoryManagement.Infrastructure.CurrentUser;
