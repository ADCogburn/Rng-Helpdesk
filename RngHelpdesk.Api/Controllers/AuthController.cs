using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RngHelpdesk.Api.Security;
using Microsoft.IdentityModel.Tokens;
using RngHelpdesk.Api.DTOs;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Contracts.Users.Queries;
using RngHelpdesk.Infrastructure.Security;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace RngHelpdesk.Api.Controllers;

[ApiController]
[Route("auth")]
public sealed class AuthController(
    ICredentialStore credentialStore,
    IConfiguration config,
    IUserSummaryReadStore userSummaryReadStore,
    ICommandHandler<ChangeOwnSignInNameCommand> changeOwnSignInNameHandler) : ControllerBase
{
    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<GetUserResponse>> GetCurrentUser(CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (!ulong.TryParse(userIdClaim, out var userId))
            return Unauthorized();

        var user = await userSummaryReadStore.GetByIdAsync(userId, cancellationToken);

        if (user is null)
            return BadRequest("User not found - contact an administrator.");

        // The Site Administrator is the one member who sees their own hidden role: the UI needs it to
        // grant them Owner-level screens. The rank stays Administrator.
        return Ok(new GetUserResponse
        (
            Id: user.UserId,
            AppRole: user.AppRole,
            ClanPoints: user.ClanPoints,
            Rank: user.Rank,
            IsActive: user.IsActive,
            DateCreated: user.DateCreated,
            DiscordAccount: user.DiscordAccount,
            RunescapeAccounts: user.RunescapeAccounts.ToList()
        ));
    }

    [HttpPost("login")]
    [EnableRateLimiting(ApiRateLimiting.LoginPolicy)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        var authenticatedUser = await credentialStore.ValidateCredentialsAsync(
            request.Username,
            request.Password,
            cancellationToken);

        if (authenticatedUser is null)
        {
            // 410, not 401: the password is right for a member who gave this sign-in name up
            // recently. The login page relies on the distinct status to say so; the new name is
            // never revealed.
            var since = DateTimeOffset.UtcNow - SignInNameRules.ChangedRecentlyWindow;

            if (await credentialStore.WasSignInNameChangedSinceAsync(request.Username, request.Password, since, cancellationToken))
                return StatusCode(StatusCodes.Status410Gone, "This sign-in name has been changed recently, please try the new one.");

            return Unauthorized();
        }

        var user = await userSummaryReadStore.GetByIdAsync(authenticatedUser.UserId, cancellationToken);

        if (user is null)
            return BadRequest("User not found - contact an administrator.");

        // 403, not 401: the credentials were correct, so this is "you may not sign in", not "who
        // are you". The login page relies on the distinct status to say "deactivated" rather than
        // "incorrect password".
        if (!user.IsActive)
            return StatusCode(StatusCodes.Status403Forbidden, "This account is deactivated - contact an administrator.");

        var claims = new[]
        {
            // No sign-in name claim: it can change while the token is live, so anything that
            // needs it looks it up by member id.
            new Claim(ClaimTypes.NameIdentifier, authenticatedUser.UserId.ToString()),
            new Claim(ClaimTypes.Role, user.AppRole.ToString())

            // Later:
            // Discord Bot flow should also issue this same normal user JWT after validating the Discord snowflake through a bot-only endpoint.
        };

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(config["Jwt:Key"]!)
        );

        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: new SigningCredentials(
                key,
                SecurityAlgorithms.HmacSha256
            )
        );

        return Ok(new LoginResponse
        {
            Token = new JwtSecurityTokenHandler().WriteToken(token),
            MustChangePassword = authenticatedUser.MustChangePassword
        });
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto request, CancellationToken cancellationToken)
    {
        if (!ulong.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
            return Unauthorized();

        if (!await credentialStore.VerifyPasswordAsync(userId, request.CurrentPassword, cancellationToken))
            return BadRequest("Current password is incorrect.");

        await credentialStore.ChangePasswordAsync(userId, request.NewPassword, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// The signed-in member's own sign-in name. Private: only the member and staff see it.
    /// </summary>
    [Authorize]
    [HttpGet("sign-in-name")]
    public async Task<ActionResult<SignInNameDto>> GetSignInName(CancellationToken cancellationToken)
    {
        if (!ulong.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
            return Unauthorized();

        var signInName = await credentialStore.GetSignInNameAsync(userId, cancellationToken);

        if (signInName is null)
            return NotFound();

        return Ok(new SignInNameDto { SignInName = signInName });
    }

    /// <summary>
    /// Changes the signed-in member's own sign-in name; they must re-enter their password.
    /// Existing sessions stay signed in.
    /// </summary>
    [Authorize]
    [HttpPut("sign-in-name")]
    public async Task<IActionResult> ChangeSignInName([FromBody] ChangeSignInNameDto request, CancellationToken cancellationToken)
    {
        if (!ulong.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
            return Unauthorized();

        var result = await changeOwnSignInNameHandler.Handle(
            new ChangeOwnSignInNameCommand(userId, request.CurrentPassword, request.NewSignInName),
            cancellationToken);

        return result.Status switch
        {
            ResultStatus.Success => NoContent(),
            ResultStatus.NotFound => NotFound(result.Error),
            _ => BadRequest(result.Error)
        };
    }
}
