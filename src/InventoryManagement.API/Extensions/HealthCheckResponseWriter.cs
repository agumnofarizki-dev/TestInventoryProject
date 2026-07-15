using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace InventoryManagement.API.Extensions;

/// <summary>
/// Writes a structured JSON response for all three health-check endpoints.
///
/// <para>
/// <strong>Response shape:</strong>
/// <code>
/// {
///   "status":        "Healthy",
///   "totalDuration": "00:00:00.0234567",
///   "checks": [
///     { "name": "self",       "status": "Healthy",   "duration": "00:00:00.0001",
///       "description": "Application process is running." },
///     { "name": "postgresql", "status": "Healthy",   "duration": "00:00:00.0210" },
///     { "name": "redis",      "status": "Unhealthy", "duration": "00:00:01.0000" }
///   ]
/// }
/// </code>
/// </para>
///
/// <para>
/// <strong>Security note:</strong> <see cref="System.Exception"/> messages are
/// intentionally omitted from the response. An exception thrown by a health
/// check (e.g. <c>Npgsql.NpgsqlException</c>) can contain the full connection
/// string including credentials. Only the programmer-supplied
/// <see cref="HealthReportEntry.Description"/> is included, which is always a
/// static, safe string.
/// </para>
/// </summary>
public static class HealthCheckResponseWriter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy   = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented          = false,
    };

    /// <summary>
    /// Serialises <paramref name="report"/> to JSON and writes it to the HTTP response.
    /// Intended to be assigned to <see cref="HealthCheckOptions.ResponseWriter"/>.
    /// </summary>
    public static Task WriteResponse(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json; charset=utf-8";

        var payload = new HealthReportPayload(
            Status:        report.Status.ToString(),
            TotalDuration: report.TotalDuration.ToString("c"),
            Checks: [.. report.Entries.Select(e => new HealthCheckPayload(
                Name:        e.Key,
                Status:      e.Value.Status.ToString(),
                Duration:    e.Value.Duration.ToString("c"),
                // Null out empty/whitespace descriptions — DefaultIgnoreCondition.WhenWritingNull
                // keeps the JSON lean for checks that have no description.
                Description: string.IsNullOrWhiteSpace(e.Value.Description)
                    ? null
                    : e.Value.Description))]);

        return context.Response.WriteAsync(
            JsonSerializer.Serialize(payload, SerializerOptions));
    }
}

// ── Private serialisation records ─────────────────────────────────────────────
// file-scoped so they are invisible outside this file.
// System.Text.Json serialises init-only positional record properties.

file sealed record HealthReportPayload(
    string                        Status,
    string                        TotalDuration,
    IReadOnlyList<HealthCheckPayload> Checks);

file sealed record HealthCheckPayload(
    string  Name,
    string  Status,
    string  Duration,
    string? Description);
