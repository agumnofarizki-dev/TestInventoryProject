namespace InventoryManagement.Application.Behaviors;

/// <summary>
/// Configuration options for <see cref="PerformanceBehavior{TRequest,TResponse}"/>.
///
/// <para>
/// Bind from <c>appsettings.json</c> in the API project:
/// <code>
/// {
///   "Application": {
///     "Performance": {
///       "WarningThresholdMs": 500
///     }
///   }
/// }
/// </code>
/// Then in <c>Program.cs</c>:
/// <code>
///     builder.Services.Configure&lt;PerformanceBehaviorOptions&gt;(
///         builder.Configuration.GetSection("Application:Performance"));
/// </code>
/// </para>
///
/// <para>
/// If no explicit configuration is supplied the default threshold of
/// <see cref="DefaultWarningThresholdMs"/> milliseconds applies.
/// </para>
/// </summary>
public sealed class PerformanceBehaviorOptions
{
    /// <summary>Default slow-request threshold: 500 ms.</summary>
    public const int DefaultWarningThresholdMs = 500;

    /// <summary>
    /// Requests whose inner execution time exceeds this value are logged at
    /// <c>Warning</c> level. Must be greater than zero.
    /// Defaults to <see cref="DefaultWarningThresholdMs"/>.
    /// </summary>
    public int WarningThresholdMs { get; set; } = DefaultWarningThresholdMs;
}
