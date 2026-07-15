// ── Authentication ────────────────────────────────────────────────────────────
//
// This folder will contain:
//
//   JwtTokenGenerator.cs
//     Implements the application's ITokenGenerator (or equivalent) interface.
//     Signs and encodes JWT access tokens using a configurable signing key,
//     audience, and issuer (read from JwtSettings configuration section).
//
//   RefreshTokenService.cs
//     Manages opaque refresh token creation, storage, and rotation.
//     Tokens are hashed before persistence to prevent disclosure if the
//     database is compromised.
//
//   JwtSettings.cs
//     Strongly-typed options class bound from appsettings.json:
//     { "JwtSettings": { "Secret": "...", "Issuer": "...", "AudienceId": "...", "ExpiryMinutes": 60 } }
//
// Dependencies added when this folder is implemented:
//   System.IdentityModel.Tokens.Jwt   (Microsoft.AspNetCore.Authentication.JwtBearer)

namespace InventoryManagement.Infrastructure.Authentication;
