# Features/Authentication/Common

Shared types scoped exclusively to the **Authentication** feature slice.

Place here:
- `AuthTokenDto` — access token + refresh token pair returned on login and token refresh
- `UserProfileDto` — authenticated user's profile data
- `AuthErrors` — static class of typed `Error` constants (`Auth.InvalidCredentials`, `Auth.TokenExpired`, `Auth.AccountLocked`, etc.)

Do **not** place cross-feature types here. Types needed by more than one feature belong in `Application/Common/` or `Application/Contracts/`.
