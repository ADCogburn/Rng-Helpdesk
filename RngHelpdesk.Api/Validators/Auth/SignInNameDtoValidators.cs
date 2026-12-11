using FluentValidation;
using RngHelpdesk.Api.DTOs;
using RngHelpdesk.Infrastructure.Security;

namespace RngHelpdesk.Api.Validators.Auth;

public sealed class ChangeSignInNameDtoValidator : AbstractValidator<ChangeSignInNameDto>
{
    public ChangeSignInNameDtoValidator()
    {
        RuleFor(x => x.CurrentPassword)
            .NotEmpty().WithMessage("Current password is required.");

        RuleFor(x => x.NewSignInName).SignInName();
    }
}

/// <summary>Validates the body of PUT admin/{id}/sign-in-name.</summary>
public sealed class SignInNameDtoValidator : AbstractValidator<SignInNameDto>
{
    public SignInNameDtoValidator()
    {
        RuleFor(x => x.SignInName).SignInName();
    }
}

internal static class SignInNameRuleExtensions
{
    /// <summary>Applies <see cref="SignInNameRules.Validate"/>, reporting its message.</summary>
    public static IRuleBuilderOptionsConditions<T, string> SignInName<T>(this IRuleBuilder<T, string> rule)
        => rule.Custom((value, context) =>
        {
            var error = SignInNameRules.Validate(value);

            if (error is not null)
                context.AddFailure(error);
        });
}
