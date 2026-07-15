namespace InventoryManagement.Domain.Common;

/// <summary>
/// Railway-oriented Result pattern. Avoids throwing exceptions for
/// expected business-rule failures while preserving strong typing.
///
/// Usage:
///   Result&lt;Product&gt; result = Product.Create(...);
///   if (result.IsFailure) return result.Error;
///   Product product = result.Value;
/// </summary>
public sealed class Result<T>
{
    private readonly T? _value;

    private Result(T value)
    {
        IsSuccess = true;
        _value = value;
        Error = Error.None;
    }

    private Result(Error error)
    {
        IsSuccess = false;
        _value = default;
        Error = error;
    }

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public Error Error { get; }

    /// <summary>
    /// The wrapped value. Only valid when IsSuccess is true.
    /// Throws InvalidOperationException on failure to prevent silent misuse.
    /// </summary>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("Cannot access Value on a failed Result.");

    public static Result<T> Success(T value) => new(value);
    public static Result<T> Failure(Error error) => new(error);

    /// <summary>Implicit conversion from T — syntactic convenience for Success cases.</summary>
    public static implicit operator Result<T>(T value) => Success(value);

    /// <summary>Implicit conversion from Error — syntactic convenience for Failure cases.</summary>
    public static implicit operator Result<T>(Error error) => Failure(error);
}

/// <summary>
/// Non-generic Result for operations that do not return a value (void-like).
/// </summary>
public sealed class Result
{
    private Result(bool isSuccess, Error error)
    {
        IsSuccess = isSuccess;
        Error = error;
    }

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public Error Error { get; }

    public static Result Success() => new(true, Error.None);
    public static Result Failure(Error error) => new(false, error);

    public static implicit operator Result(Error error) => Failure(error);
}
