namespace InventoryManagement.Application.Common;

/// <summary>
/// Represents the outcome of an operation that produces no value.
///
/// <para>
/// A <see cref="Result"/> is either successful — carrying <see cref="Error.None"/> —
/// or failed — carrying a structured <see cref="Error"/> that describes what went
/// wrong. This eliminates the need to throw exceptions for expected domain failures
/// and keeps handler return types honest.
/// </para>
///
/// <para>Commands that produce a value should use <see cref="Result{T}"/> instead.</para>
///
/// <para>Usage:
/// <code>
///     // Success
///     return Result.Success();
///
///     // Domain failure
///     return Result.Failure(Error.NotFound("Product.NotFound", $"Product '{id}' was not found."));
///
///     // Implicit conversion — Error implicitly wraps itself in Result.Failure(...)
///     return Error.NotFound("Product.NotFound", $"Product '{id}' was not found.");
///
///     // Consuming a result (e.g. in a controller)
///     return result.Match(
///         onSuccess: () => NoContent(),
///         onFailure: error => Problem(detail: error.Description));
/// </code>
/// </para>
/// </summary>
public class Result
{
    // ── Constructor ───────────────────────────────────────────────────────────

    protected Result(bool isSuccess, Error error)
    {
        if (isSuccess && error != Error.None)
            throw new InvalidOperationException("A successful result must carry Error.None.");

        if (!isSuccess && error == Error.None)
            throw new InvalidOperationException("A failure result must carry a non-None error.");

        IsSuccess = isSuccess;
        Error = error;
    }

    // ── Properties ────────────────────────────────────────────────────────────

    /// <summary><c>true</c> when the operation completed without errors.</summary>
    public bool IsSuccess { get; }

    /// <summary><c>true</c> when the operation failed.</summary>
    public bool IsFailure => !IsSuccess;

    /// <summary>
    /// The structured error describing the failure.
    /// Equals <see cref="Error.None"/> for a successful result.
    /// </summary>
    public Error Error { get; }

    // ── Factories ─────────────────────────────────────────────────────────────

    /// <summary>Returns a successful result with no value.</summary>
    public static Result Success() => new(true, Error.None);

    /// <summary>Returns a failed result carrying <paramref name="error"/>.</summary>
    public static Result Failure(Error error) => new(false, error);

    /// <summary>Returns a successful result carrying <paramref name="value"/>.</summary>
    public static Result<T> Success<T>(T value) => new(value, Error.None);

    /// <summary>
    /// Returns a failed result of type <typeparamref name="T"/> carrying
    /// <paramref name="error"/>. <c>Value</c> will be <c>default</c>.
    /// </summary>
    public static Result<T> Failure<T>(Error error) => new(default, error);

    // ── Match ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Projects the result into <typeparamref name="TOut"/> by calling
    /// <paramref name="onSuccess"/> when successful, or <paramref name="onFailure"/>
    /// with the carried <see cref="Error"/> otherwise.
    ///
    /// <para>
    /// Primary use case is mapping results to HTTP responses in controllers
    /// without repeating <c>if (result.IsFailure)</c> everywhere:
    /// <code>
    ///     return result.Match(
    ///         onSuccess: () => NoContent(),
    ///         onFailure: error => error.Type switch
    ///         {
    ///             ErrorType.NotFound     => NotFound(),
    ///             ErrorType.Conflict     => Conflict(),
    ///             ErrorType.Forbidden    => Forbid(),
    ///             ErrorType.Unauthorized => Unauthorized(),
    ///             _                      => BadRequest(error.Description)
    ///         });
    /// </code>
    /// </para>
    /// </summary>
    public TOut Match<TOut>(Func<TOut> onSuccess, Func<Error, TOut> onFailure) =>
        IsSuccess ? onSuccess() : onFailure(Error);
}

/// <summary>
/// Represents the outcome of an operation that produces a value of type
/// <typeparamref name="T"/> on success.
///
/// <para>
/// On success, <see cref="Value"/> holds the result and <see cref="Result.Error"/>
/// equals <see cref="Error.None"/>. On failure, <see cref="Value"/> is <c>default</c>
/// and <see cref="Result.Error"/> carries a structured <see cref="Error"/>.
/// </para>
///
/// <para>Usage:
/// <code>
///     // Success
///     return Result.Success(createdDto);
///
///     // Failure
///     return Result.Failure&lt;ProductDto&gt;(Error.NotFound("Product.NotFound", $"Product '{id}' not found."));
///
///     // Implicit from value — success
///     return dto;
///
///     // Implicit from Error — failure
///     return Error.NotFound("Product.NotFound", $"Product '{id}' not found.");
///
///     // Consuming (e.g. in a controller)
///     return result.Match(
///         onSuccess: dto   => Ok(dto),
///         onFailure: error => error.Type switch
///         {
///             ErrorType.NotFound     => NotFound(),
///             ErrorType.Conflict     => Conflict(),
///             ErrorType.Forbidden    => Forbid(),
///             ErrorType.Unauthorized => Unauthorized(),
///             ErrorType.Validation   => UnprocessableEntity(error.Description),
///             _                      => BadRequest(error.Description)
///         });
/// </code>
/// </para>
/// </summary>
/// <typeparam name="T">The type of the value carried on success.</typeparam>
public sealed class Result<T> : Result
{
    // ── Constructor ───────────────────────────────────────────────────────────

    internal Result(T? value, Error error)
        : base(error == Error.None, error)
    {
        // Guard: a successful Result<T> must always carry a non-null value so
        // that consumers can call Value! without a silent null dereference.
        if (error == Error.None && value is null)
            throw new InvalidOperationException(
                $"A successful Result<{typeof(T).Name}> must carry a non-null value.");

        Value = value;
    }

    // ── Properties ────────────────────────────────────────────────────────────

    /// <summary>
    /// The value produced by the operation.
    /// Guaranteed non-null when <see cref="Result.IsSuccess"/> is <c>true</c>.
    /// </summary>
    public T? Value { get; }

    // ── Implicit conversions ──────────────────────────────────────────────────

    /// <summary>
    /// Wraps <paramref name="value"/> in a successful <see cref="Result{T}"/>.
    /// Enables concise handler returns: <c>return dto;</c>
    /// </summary>
    public static implicit operator Result<T>(T value) => Result.Success(value);

    /// <summary>
    /// Wraps <paramref name="error"/> in a failed <see cref="Result{T}"/>.
    /// Enables concise handler returns: <c>return Error.NotFound(...);</c>
    /// </summary>
    public static implicit operator Result<T>(Error error) => Result.Failure<T>(error);

    // ── Match ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Projects the result into <typeparamref name="TOut"/> by calling
    /// <paramref name="onSuccess"/> with <see cref="Value"/> when successful, or
    /// <paramref name="onFailure"/> with the carried <see cref="Result.Error"/> otherwise.
    ///
    /// <para>
    /// Primary use case is mapping results to HTTP responses:
    /// <code>
    ///     return result.Match(
    ///         onSuccess: dto   => Ok(dto),
    ///         onFailure: error => error.Type switch
    ///         {
    ///             ErrorType.NotFound     => NotFound(),
    ///             ErrorType.Conflict     => Conflict(),
    ///             ErrorType.Forbidden    => Forbid(),
    ///             ErrorType.Unauthorized => Unauthorized(),
    ///             ErrorType.Validation   => UnprocessableEntity(error.Description),
    ///             _                      => BadRequest(error.Description)
    ///         });
    /// </code>
    /// </para>
    /// </summary>
    public TOut Match<TOut>(Func<T, TOut> onSuccess, Func<Error, TOut> onFailure) =>
        IsSuccess ? onSuccess(Value!) : onFailure(Error);
}
