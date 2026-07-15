using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Authentication.RefreshToken;

namespace InventoryManagement.Application.UnitTests.Features.Authentication.Commands.RefreshToken;

public sealed class RefreshTokenValidatorTests
{
    private readonly RefreshTokenValidator _validator = new();

    private static RefreshTokenCommand ValidCommand() =>
        new("valid-refresh-token-value", "127.0.0.1", "TestAgent");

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
    public void Validate_NullIpAndUserAgent_NoErrors()
        => _validator.TestValidate(ValidCommand() with { IpAddress = null, UserAgent = null })
            .ShouldNotHaveAnyValidationErrors();
}
