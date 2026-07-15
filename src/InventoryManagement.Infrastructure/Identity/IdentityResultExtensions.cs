using InventoryManagement.Application.Common;
using Microsoft.AspNetCore.Identity;


namespace InventoryManagement.Infrastructure.Identity;

/// <summary>
/// Extension methods that translate <see cref="IdentityResult"/> failures into
/// the application-layer <see cref="Result"/> pattern, keeping the Application
/// layer free of any ASP.NET Core Identity dependency.
/// </summary>
public static class IdentityResultExtensions
{
    /// <summary>
    /// Converts a failed <see cref="IdentityResult"/> to a <see cref="Result"/>
    /// containing the first Identity error description.
    /// </summary>
    /// <remarks>
    /// Always returns <see cref="Result.Failure"/> — callers must guard against
    /// invoking this on a <see cref="IdentityResult.Succeeded"/> result.
    /// </remarks>
    public static Result ToApplicationResult(this IdentityResult identityResult)
    {
        if (identityResult.Succeeded)
            return Result.Success();

        var firstError = identityResult.Errors.FirstOrDefault();
        return Result.Failure(Error.Validation(
            firstError?.Code        ?? "Identity.Error",
            firstError?.Description ?? "An identity operation failed."));
    }

    /// <summary>
    /// Converts a failed <see cref="IdentityResult"/> to a typed
    /// <see cref="Result{T}"/> failure.
    /// </summary>
    public static Result<T> ToApplicationResult<T>(this IdentityResult identityResult)
    {
        if (identityResult.Succeeded)
            throw new InvalidOperationException(
                "Cannot convert a succeeded IdentityResult to a typed Result failure. " +
                "Provide the value explicitly.");

        var firstError = identityResult.Errors.FirstOrDefault();
        return Result.Failure<T>(Error.Validation(
            firstError?.Code        ?? "Identity.Error",
            firstError?.Description ?? "An identity operation failed."));
    }
}
