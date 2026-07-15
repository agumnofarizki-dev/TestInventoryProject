using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Authentication.Login;

namespace InventoryManagement.Application.UnitTests.Features.Authentication.Commands.Login;

public sealed class LoginCommandValidatorTests
{
    private readonly LoginValidator _validator = new();

    private static LoginCommand ValidCommand() =>
        new("testuser@example.com", "SuperSecure123!", null, null, null);

    [Fact]
    public void Validate_ValidCommand_NoErrors()
        => _validator.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyUsernameOrEmail_FailsOnUsernameOrEmail(string value)
        => _validator.TestValidate(ValidCommand() with { UsernameOrEmail = value })
            .ShouldHaveValidationErrorFor(x => x.UsernameOrEmail);

    [Fact]
    public void Validate_UsernameOrEmailTooLong_FailsOnUsernameOrEmail()
    {
        var longValue = new string('a', 257);
        _validator.TestValidate(ValidCommand() with { UsernameOrEmail = longValue })
            .ShouldHaveValidationErrorFor(x => x.UsernameOrEmail);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyPassword_FailsOnPassword(string value)
        => _validator.TestValidate(ValidCommand() with { Password = value })
            .ShouldHaveValidationErrorFor(x => x.Password);

    [Fact]
    public void Validate_PasswordTooLong_FailsOnPassword()
    {
        var longPassword = new string('p', 101);
        _validator.TestValidate(ValidCommand() with { Password = longPassword })
            .ShouldHaveValidationErrorFor(x => x.Password);
    }

    [Fact]
    public void Validate_PasswordAt100Chars_NoErrors()
    {
        var maxPassword = new string('p', 100);
        _validator.TestValidate(ValidCommand() with { Password = maxPassword })
            .ShouldNotHaveValidationErrorFor(x => x.Password);
    }

    [Fact]
    public void Validate_DeviceNameIsOptional_NoErrors()
        => _validator.TestValidate(ValidCommand() with { DeviceName = null })
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_UsernameFormat_AcceptsUsername()
        => _validator.TestValidate(ValidCommand() with { UsernameOrEmail = "johndoe" })
            .ShouldNotHaveAnyValidationErrors();
}
