namespace InventoryManagement.Application.Common.Authentication;

/// <summary>
/// Strongly-typed representation of the <c>JwtSettings</c> configuration section.
///
/// <para>
/// Bound via the Options pattern in Infrastructure so that Application handlers
/// and abstractions can declare a dependency on
/// <see cref="Microsoft.Extensions.Options.IOptions{JwtOptions}"/> without
/// taking a direct dependency on <c>IConfiguration</c> or any infrastructure
/// package.
/// </para>
///
/// <para>
/// appsettings.json section:
/// <code>
/// "JwtSettings": {
///   "Secret":                "&lt;min-32-char key&gt;",
///   "Issuer":                "InventoryManagement",
///   "Audience":              "InventoryManagement",
///   "ExpiryMinutes":         60,
///   "RefreshTokenExpiryDays": 7
/// }
/// </code>
/// </para>
/// </summary>
public sealed class JwtOptions
{
    /// <summary>Configuration section name used for binding.</summary>
    public const string SectionName = "JwtSettings";

    /// <summary>
    /// HMAC-SHA256 signing secret. Must be at least 32 characters (256 bits).
    /// Store in environment variables or a secrets manager — never commit to source control.
    /// </summary>
    public string Secret { get; init; } = string.Empty;

    /// <summary>
    /// Token issuer claim (<c>iss</c>). Identifies the authority that issued the token.
    /// Must match the value configured in the JWT Bearer validation parameters.
    /// </summary>
    public string Issuer { get; init; } = "InventoryManagement";

    /// <summary>
    /// Token audience claim (<c>aud</c>). Identifies the intended recipients.
    /// Must match the value configured in the JWT Bearer validation parameters.
    /// </summary>
    public string Audience { get; init; } = "InventoryManagement";

    /// <summary>
    /// Access token lifetime in minutes. Defaults to 60.
    /// Short-lived access tokens limit the exposure window if a token is stolen.
    /// </summary>
    public int ExpiryMinutes { get; init; } = 60;

    /// <summary>
    /// Opaque refresh token lifetime in days. Defaults to 7.
    /// Refresh tokens are stored in the database and can be revoked server-side.
    /// </summary>
    public int RefreshTokenExpiryDays { get; init; } = 7;
}
