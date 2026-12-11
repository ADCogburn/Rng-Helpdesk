using RngHelpdesk.Api.DTOs;
using RngHelpdesk.Api.Validators.Auth;

namespace RngHelpdesk.Api.Tests.Validators.Auth;

public class SignInNameDtoValidatorTests
{
    private readonly SignInNameDtoValidator _validator = new();
    private readonly ChangeSignInNameDtoValidator _changeValidator = new();

    [Theory]
    [InlineData("Wa t")]
    [InlineData("Proto")]
    [InlineData("pro_to.husky-1")]
    [InlineData("  abc  ")]
    [InlineData("abcdefghijklmnopqrstuvwx")]
    public void Validate_AllowedName_IsValid(string name)
    {
        Assert.True(_validator.Validate(new SignInNameDto { SignInName = name }).IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("abcdefghijklmnopqrstuvwxy")]
    [InlineData("pro@to")]
    [InlineData("naïve")]
    public void Validate_DisallowedName_ReturnsErrorOnSignInName(string name)
    {
        var error = Assert.Single(_validator.Validate(new SignInNameDto { SignInName = name }).Errors);

        Assert.Equal(nameof(SignInNameDto.SignInName), error.PropertyName);
    }

    [Fact]
    public void ValidateChange_MissingCurrentPassword_ReturnsErrorOnCurrentPassword()
    {
        var error = Assert.Single(_changeValidator.Validate(new ChangeSignInNameDto { CurrentPassword = "", NewSignInName = "Proto" }).Errors);

        Assert.Equal(nameof(ChangeSignInNameDto.CurrentPassword), error.PropertyName);
    }
}
