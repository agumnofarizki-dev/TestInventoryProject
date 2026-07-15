using System.Reflection;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace InventoryManagement.Application.Behaviors;

/// <summary>
/// MediatR pipeline behaviour that adds Redis-backed caching to any query
/// that implements <see cref="ICacheableQuery{TResponse}"/>.
///
/// <para>
/// Pipeline position (last, immediately before the handler):
///   UnhandledExceptionBehavior → LoggingBehavior → PerformanceBehavior
///   → AuthorizationBehavior → ValidationBehavior → <strong>CachingBehavior</strong> → Handler
/// </para>
///
/// <para>
/// <strong>Commands are unconditionally excluded.</strong><br/>
/// The behavior checks whether the incoming request implements
/// <see cref="ICacheable"/> as a lightweight runtime type-test. Commands
/// — which implement <c>ICommand</c> / <c>ICommand{T}</c> — never implement
/// <see cref="ICacheable"/>. They therefore pass through with zero overhead
/// (a single <c>is</c> pattern check).
/// </para>
///
/// <para>
/// <strong>Result-type safety.</strong><br/>
/// Queries return <c>Result&lt;TInner&gt;</c>. Caching the whole <c>Result&lt;T&gt;</c>
/// wrapper is avoided because <c>Result&lt;T&gt;</c> uses a private constructor
/// that JSON cannot reconstruct. Instead, only the <em>inner</em> value
/// (<c>TInner</c>) is stored in Redis as plain JSON, and a fresh
/// <c>Result.Success(value)</c> wrapper is constructed on cache hit.
/// </para>
///
/// <para>
/// <strong>Generic method dispatch.</strong><br/>
/// <c>ICacheService.GetAsync&lt;T&gt;</c> and <c>SetAsync&lt;T&gt;</c> require
/// <c>T : class</c> with a concrete type argument. Because the inner type is
/// only known at runtime (it is a generic parameter of <c>Result&lt;T&gt;</c>),
/// the behaviour caches the reflected <see cref="MethodInfo"/> instances in
/// static fields that are computed once per unique
/// <c>CachingBehavior&lt;TRequest, TResponse&gt;</c> instantiation (JIT lifetime)
/// — zero per-request allocation.
/// </para>
///
/// <para>
/// <strong>Error contract.</strong><br/>
/// Failures returned by the handler (<c>Result.IsFailure</c>) are never stored
/// in the cache. Only successful responses are persisted. Cache-infrastructure
/// errors are absorbed by <see cref="ICacheService"/> and surfaced as log
/// warnings, so the handler result is always returned to the caller.
/// </para>
/// </summary>
public sealed class CachingBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    // ── Static, per-type-instantiation setup ─────────────────────────────────
    //
    // These fields are initialised once when the CLR JIT-compiles the closed
    // generic type CachingBehavior<TRequest, TResponse>. They are shared by
    // all instances of the behavior for the same TRequest/TResponse pair.

    /// <summary>
    /// The TInner type extracted from Result&lt;TInner&gt;, or null when TResponse
    /// is not a Result&lt;T&gt; (non-query responses; behavior becomes a pass-through).
    /// </summary>
    private static readonly Type? InnerType;

    /// <summary>Reflected, closed-generic <c>ICacheService.GetAsync&lt;TInner&gt;</c>.</summary>
    private static readonly MethodInfo? GetAsyncMethod;

    /// <summary>Reflected, closed-generic <c>ICacheService.SetAsync&lt;TInner&gt;</c>.</summary>
    private static readonly MethodInfo? SetAsyncMethod;

    static CachingBehavior()
    {
        var responseType = typeof(TResponse);
        if (!responseType.IsGenericType ||
            responseType.GetGenericTypeDefinition() != typeof(Result<>))
            return; // TResponse is not Result<T> — caching cannot apply

        InnerType = responseType.GetGenericArguments()[0];

        var serviceType = typeof(ICacheService);
        GetAsyncMethod  = serviceType
            .GetMethod(nameof(ICacheService.GetAsync))!
            .MakeGenericMethod(InnerType);
        SetAsyncMethod  = serviceType
            .GetMethod(nameof(ICacheService.SetAsync))!
            .MakeGenericMethod(InnerType);
    }

    // ── Instance state ────────────────────────────────────────────────────────

    private readonly ICacheService                                _cache;
    private readonly IOptions<CacheOptions>                       _options;
    private readonly ILogger<CachingBehavior<TRequest, TResponse>> _logger;

    public CachingBehavior(
        ICacheService                                cache,
        IOptions<CacheOptions>                       options,
        ILogger<CachingBehavior<TRequest, TResponse>> logger)
    {
        _cache   = cache;
        _options = options;
        _logger  = logger;
    }

    // ── Pipeline entry-point ─────────────────────────────────────────────────

    public async Task<TResponse> Handle(
        TRequest                          request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken                 cancellationToken)
    {
        // Gate 1 — only ICacheable queries participate.
        // Commands never implement ICacheable and always fall through here.
        if (request is not ICacheable cacheable || InnerType is null)
            return await next(cancellationToken);

        var requestName = typeof(TRequest).Name;

        // Gate 2 — attempt cache read unless the caller set SkipCache = true.
        // SkipCache forces the handler to run and refreshes the cached entry.
        if (!cacheable.SkipCache)
        {
            var hit = await ReadCacheAsync(cacheable.CacheKey, cancellationToken);
            if (hit is not null)
            {
                _logger.LogDebug(
                    "[Cache] HIT  {Request} | key={Key}",
                    requestName, cacheable.CacheKey);

                return BuildSuccessResult(hit);
            }

            _logger.LogDebug(
                "[Cache] MISS {Request} | key={Key}",
                requestName, cacheable.CacheKey);
        }
        else
        {
            _logger.LogDebug(
                "[Cache] SKIP {Request} | key={Key} (SkipCache=true, refreshing)",
                requestName, cacheable.CacheKey);
        }

        // Execute the real handler
        var response = await next(cancellationToken);

        // Only cache successful results.
        // Errors (NotFound, Validation, etc.) must never be persisted in the cache.
        if (response is Result { IsSuccess: true })
        {
            var value = (object?)((dynamic)response).Value;

            if (value is not null)
            {
                var expiration = _options.Value.Resolve(cacheable.ExpirationPolicy);

                await WriteCacheAsync(
                    cacheable.CacheKey,
                    value,
                    expiration,
                    cancellationToken);

                _logger.LogDebug(
                    "[Cache] SET  {Request} | key={Key} | policy={Policy} | expiry={Expiry}",
                    requestName, cacheable.CacheKey,
                    cacheable.ExpirationPolicy, expiration);
            }
        }

        return response;
    }

    // ── Cache helpers ─────────────────────────────────────────────────────────

    /// <summary>
    /// Invokes <c>ICacheService.GetAsync&lt;TInner&gt;(key, ct)</c> via the
    /// pre-built <see cref="GetAsyncMethod"/> and returns the boxed result.
    /// Returns <c>null</c> on cache miss or infrastructure error (the service
    /// absorbs exceptions).
    /// </summary>
    private async Task<object?> ReadCacheAsync(string key, CancellationToken ct)
    {
        var task = (Task)GetAsyncMethod!.Invoke(_cache, [key, ct])!;
        await task.ConfigureAwait(false);
        return ((dynamic)task).Result;
    }

    /// <summary>
    /// Invokes <c>ICacheService.SetAsync&lt;TInner&gt;(key, value, expiry, ct)</c>
    /// via the pre-built <see cref="SetAsyncMethod"/>.
    /// </summary>
    private async Task WriteCacheAsync(
        string            key,
        object            value,
        TimeSpan?         expiration,
        CancellationToken ct)
    {
        var task = (Task)SetAsyncMethod!.Invoke(_cache, [key, value, expiration, ct])!;
        await task.ConfigureAwait(false);
    }

    /// <summary>
    /// Wraps the deserialized inner value back into a successful
    /// <c>Result&lt;TInner&gt;</c> using the static implicit conversion on
    /// <c>Result</c>. The <c>dynamic</c> dispatch resolves the correct
    /// generic overload at runtime.
    /// </summary>
    private static TResponse BuildSuccessResult(object value) =>
        (TResponse)(object)Result.Success((dynamic)value);
}
