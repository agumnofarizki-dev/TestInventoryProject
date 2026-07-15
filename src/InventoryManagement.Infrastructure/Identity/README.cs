// ── Identity ──────────────────────────────────────────────────────────────────
//
// This folder will contain:
//
//   IdentityService.cs
//     High-level wrapper around ASP.NET Core Identity's UserManager<T> and
//     SignInManager<T>. Implements application-layer interfaces for:
//       - Registering a new user (hashing password, assigning default role)
//       - Authenticating (checking credentials, returning Result<AccessToken>)
//       - Changing password
//       - Assigning / revoking roles
//
//   ApplicationUserClaimsFactory.cs
//     Extends DefaultClaimsFactory to add custom claims (e.g., user ID as
//     a NameIdentifier Guid, full name, tenant ID) to the ClaimsPrincipal
//     so CurrentUserService reads them reliably.
//
//   IdentityResultExtensions.cs
//     Maps IdentityResult errors to Application-layer Result failures so
//     that Identity errors propagate uniformly through the CQRS pipeline.
//
// Dependencies added when this folder is implemented:
//   Microsoft.AspNetCore.Identity.EntityFrameworkCore  (already in Persistence)

namespace InventoryManagement.Infrastructure.Identity;
