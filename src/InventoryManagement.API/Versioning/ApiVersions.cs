namespace InventoryManagement.API.Versioning;

/// <summary>
/// Centralised string constants for every supported API version.
///
/// <para>
/// Used in <c>[ApiVersion(...)]</c> and <c>[MapToApiVersion(...)]</c> attributes
/// on controllers and actions so the version string is never a magic literal.
/// </para>
///
/// <para>
/// <strong>Versioning conventions for this project:</strong>
/// <list type="bullet">
///   <item>
///     <term>One controller per major version</term>
///     <description>
///     When a version introduces breaking changes to an endpoint, create a new
///     controller class (<c>ProductsV2Controller</c>) decorated with
///     <c>[ApiVersion(ApiVersions.V2)]</c>.  The old controller is decorated with
///     <c>[ApiVersion(ApiVersions.V1)]</c> and remains unchanged.
///     </description>
///   </item>
///   <item>
///     <term>Additive changes stay in the same controller</term>
///     <description>
///     If a new action is non-breaking (new endpoint, new optional field), add it
///     to the existing controller and mark it with
///     <c>[MapToApiVersion(ApiVersions.V1)]</c> and any newer versions it applies to.
///     </description>
///   </item>
///   <item>
///     <term>Deprecation</term>
///     <description>
///     When a version is sunset, add <c>Deprecated = true</c> to its
///     <c>[ApiVersion]</c> attribute.  <c>ConfigureSwaggerOptions</c> appends a
///     deprecation notice to the Swagger doc automatically, and the
///     <c>api-deprecated-versions</c> response header notifies API clients.
///     </description>
///   </item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Example — v1 controller (current):</strong>
/// <code>
/// [ApiVersion(ApiVersions.V1)]
/// [Route("api/v{version:apiVersion}/[controller]")]
/// public sealed class ProductsController : ControllerBase { ... }
/// </code>
/// </para>
///
/// <para>
/// <strong>Example — v2 controller (future):</strong>
/// <code>
/// [ApiVersion(ApiVersions.V2)]
/// [Route("api/v{version:apiVersion}/[controller]")]
/// public sealed class ProductsV2Controller : ControllerBase { ... }
/// </code>
/// </para>
///
/// <para>
/// <strong>Example — deprecating v1:</strong>
/// <code>
/// [ApiVersion(ApiVersions.V1, Deprecated = true)]
/// public sealed class ProductsController : ControllerBase { ... }
/// </code>
/// </para>
/// </summary>
public static class ApiVersions
{
    /// <summary>API version 1.0 — the current stable version.</summary>
    public const string V1 = "1.0";

    /// <summary>
    /// API version 2.0 — reserved for the next major version.
    /// Add this constant to a new controller's <c>[ApiVersion]</c> attribute
    /// when the first v2 endpoint is introduced.
    /// </summary>
    public const string V2 = "2.0";
}
