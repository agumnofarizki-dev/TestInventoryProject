using InventoryManagement.Application.Exceptions;
using InventoryManagement.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

// Aliases to resolve the name collision between the Application and Domain
// layers, both of which define NotFoundException and ConflictException.
using AppValidationException  = InventoryManagement.Application.Exceptions.ValidationException;
using AppNotFoundException    = InventoryManagement.Application.Exceptions.NotFoundException;
using AppConflictException    = InventoryManagement.Application.Exceptions.ConflictException;
using DomainNotFoundException = InventoryManagement.Domain.Exceptions.NotFoundException;
using DomainConflictException = InventoryManagement.Domain.Exceptions.ConflictException;

namespace InventoryManagement.API.Middlewares;

/// <summary>
/// Translates all exceptions that escape the MediatR pipeline into RFC 7807
/// <see cref="ProblemDetails"/> HTTP responses.
///
/// <para>
/// Registered as an <see cref="IExceptionHandler"/> and invoked automatically
/// by <c>app.UseExceptionHandler()</c> in
/// <see cref="Extensions.ApplicationBuilderExtensions.UsePresentation"/>.
/// </para>
///
/// <para>
/// <strong>Mapping table:</strong>
/// <list type="table">
///   <listheader><term>Exception</term><description>HTTP status</description></listheader>
///   <item><term><see cref="AppValidationException"/></term>    <description>422 — includes field-keyed <c>errors</c> extension</description></item>
///   <item><term><see cref="AppNotFoundException"/></term>       <description>404</description></item>
///   <item><term><see cref="AppConflictException"/></term>       <description>409</description></item>
///   <item><term><see cref="UnauthorizedException"/></term>      <description>401</description></item>
///   <item><term><see cref="ForbiddenException"/></term>         <description>403</description></item>
///   <item><term><see cref="InsufficientStockException"/></term> <description>422</description></item>
///   <item><term><see cref="BusinessRuleException"/></term>      <description>422</description></item>
///   <item><term><see cref="DomainNotFoundException"/></term>    <description>404</description></item>
///   <item><term><see cref="DomainConflictException"/></term>    <description>409</description></item>
///   <item><term><see cref="DomainException"/> (base)</term>     <description>400</description></item>
///   <item><term>Any other exception</term>                      <description>500 — detail hidden in production</description></item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Production safety:</strong> for HTTP 500 responses the <c>Detail</c>
/// field is replaced with a generic message to prevent leaking stack traces,
/// connection strings, or file-system paths. In Development the real message is
/// preserved so developers see the full cause.
/// </para>
/// </summary>
public sealed class ExceptionHandlingMiddleware : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetailsService;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(
        IProblemDetailsService problemDetailsService,
        IHostEnvironment environment,
        ILogger<ExceptionHandlingMiddleware> logger)
    {
        _problemDetailsService = problemDetailsService;
        _environment           = environment;
        _logger                = logger;
    }

    /// <inheritdoc/>
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title, extensions) = MapException(exception);

        LogException(exception, statusCode);

        httpContext.Response.StatusCode = statusCode;

        var context = new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception   = exception
        };

        context.ProblemDetails.Status = statusCode;
        context.ProblemDetails.Title  = title;
        context.ProblemDetails.Detail = ResolveDetail(exception, statusCode);
        context.ProblemDetails.Type   = $"https://httpstatuses.io/{statusCode}";

        // Merge any exception-specific extension properties (e.g. validation errors).
        if (extensions is not null)
            foreach (var (key, value) in extensions)
                context.ProblemDetails.Extensions[key] = value;

        await _problemDetailsService.WriteAsync(context);

        return true;
    }

    // ── Exception → HTTP status mapping ───────────────────────────────────────
    // Patterns are ordered from most-specific to least-specific. C# switch
    // expressions short-circuit on the first matching arm.

    private static (int status, string title, IDictionary<string, object?>? extensions)
        MapException(Exception exception) => exception switch
    {
        // ── Application layer ─────────────────────────────────────────────────

        AppValidationException ve => (
            StatusCodes.Status422UnprocessableEntity,
            "Validation Failed",
            new Dictionary<string, object?> { ["errors"] = ve.Errors }),

        AppNotFoundException =>
            (StatusCodes.Status404NotFound, "Not Found", null),

        AppConflictException =>
            (StatusCodes.Status409Conflict, "Conflict", null),

        UnauthorizedException =>
            (StatusCodes.Status401Unauthorized, "Unauthorized", null),

        ForbiddenException =>
            (StatusCodes.Status403Forbidden, "Forbidden", null),

        // ── Domain layer ──────────────────────────────────────────────────────
        // InsufficientStockException extends BusinessRuleException — must come first.

        InsufficientStockException =>
            (StatusCodes.Status422UnprocessableEntity, "Insufficient Stock", null),

        BusinessRuleException =>
            (StatusCodes.Status422UnprocessableEntity, "Business Rule Violation", null),

        DomainNotFoundException =>
            (StatusCodes.Status404NotFound, "Not Found", null),

        DomainConflictException =>
            (StatusCodes.Status409Conflict, "Conflict", null),

        DomainException =>
            (StatusCodes.Status400BadRequest, "Domain Error", null),

        // ── Infrastructure layer ──────────────────────────────────────────────

        DbUpdateConcurrencyException =>
            (StatusCodes.Status409Conflict, "Concurrency Conflict", null),

        // ── Catch-all ─────────────────────────────────────────────────────────

        _ => (StatusCodes.Status500InternalServerError, "Internal Server Error", null)
    };

    // ── Exception logging ─────────────────────────────────────────────────────

    private void LogException(Exception exception, int statusCode)
    {
        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            // Unexpected server error — log at Error with full exception for
            // investigation. Stack trace and all inner exceptions are preserved.
            _logger.LogError(exception,
                "Unhandled exception {ExceptionType} resulted in HTTP {StatusCode}",
                exception.GetType().Name, statusCode);
        }
        else
        {
            // Expected domain / application exception mapped to a 4xx status.
            // Log at Debug so development logs show context but production logs
            // stay quiet. UseSerilogRequestLogging covers production monitoring
            // of 4xx rates via the HTTP request log event.
            _logger.LogDebug(
                "Expected exception {ExceptionType} resulted in HTTP {StatusCode}: {ExceptionMessage}",
                exception.GetType().Name, statusCode, exception.Message);
        }
    }

    // ── Detail resolution ─────────────────────────────────────────────────────

    private string ResolveDetail(Exception exception, int statusCode)
    {
        // For unexpected server errors, hide implementation details in production.
        // Known, mapped exceptions (4xx) always surface their message — they are
        // intentionally raised with client-facing text.
        if (statusCode == StatusCodes.Status500InternalServerError
            && !_environment.IsDevelopment())
        {
            return "An unexpected error occurred. Please try again later.";
        }

        return exception.Message;
    }
}
