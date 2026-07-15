using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Authentication.Logout;

namespace InventoryManagement.Application.UnitTests.Features.Authentication.Commands.Logout;

public sealed class LogoutValidatorTests
{
    private readonly LogoutValidator _validator = new();

    private static LogoutCommand ValidCommand() =>
        new("some-refresh-token-value", "127.0.0.1");

    [Fact]
    public void Validate_ValidCommand_NoErrors()
        => _validator.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyRefreshToken_FailsOnRefreshToken(string value)
        => _validator.TestValidate(ValidCommand() with { RefreshToken = value })
            .ShouldHaveValidationErrorFor(x => x.RefreshToken);

    [Fact]
    public void Validate_RefreshTokenTooLong_FailsOnRefreshToken()
    {
        var longToken = new string('t', 513);
        _validator.TestValidate(ValidCommand() with { RefreshToken = longToken })
            .ShouldHaveValidationErrorFor(x => x.RefreshToken);
    }

    [Fact]
    public void Validate_RefreshTokenAt512Chars_NoErrors()
    {
        var maxToken = new string('t', 512);
        _validator.TestValidate(ValidCommand() with { RefreshToken = maxToken })
            .ShouldNotHaveValidationErrorFor(x => x.RefreshToken);
    }

    [Fact]
    public void Validate_NullIpAddress_NoErrors()
        => _validator.TestValidate(ValidCommand() with { IpAddress = null })
            .ShouldNotHaveAnyValidationErrors();
}
