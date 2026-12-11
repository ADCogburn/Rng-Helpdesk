namespace RngHelpdesk.Api.DTOs;

public sealed class SignInNameDto
{
    public string SignInName { get; init; } = string.Empty;
}

/// <summary>Body of PUT auth/sign-in-name: a member changing their own sign-in name.</summary>
public sealed class ChangeSignInNameDto
{
    public string CurrentPassword { get; init; } = string.Empty;
    public string NewSignInName { get; init; } = string.Empty;
}
