using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RngHelpdesk.Api.Discord;
using RngHelpdesk.Api.Discord.Applications;
using RngHelpdesk.Api.DTOs;
using RngHelpdesk.Api.Helpers;
using RngHelpdesk.Api.Security;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Contracts.Users.Commands;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Api.Controllers;

[ApiController]
[Authorize(Policy = AuthPolicies.AdminPlus)]
[Route("[controller]")]
public sealed class AdminController(
                        ICommandHandler<ChangeUserRoleCommand> changeUserRoleHandler,
                        ICommandHandler<CreateUserRequest, CreateUserResponse> createUserHandler,
                        ICommandHandler<DeactivateUserRequest> deactivateUserHandler,
                        ICommandHandler<ReactivateUserRequest> reactivateUserHandler,
                        ICommandHandler<ChangeMemberSignInNameCommand> changeMemberSignInNameHandler,
                        IQueryHandler<GetMemberSignInNameQuery, GetMemberSignInNameResponse> getMemberSignInNameHandler,
                        ICommandHandler<ResetMemberPasswordCommand, ResetMemberPasswordResponse> resetMemberPasswordHandler,
                        IDiscordApi discordApi,
                        ILogger<AdminController> logger) : ControllerBase
{
    /// <summary>
    /// Creates a new user and generates temporary login credentials.
    /// </summary>
    [HttpPost("create")]
    public async Task<ActionResult<CreateUserResponse>> CreateUser([FromBody] CreateUserRequest request, CancellationToken cancellationToken)
    {
        request.ActingUserId = User.GetUserId();

        var result = await createUserHandler.Handle(request, cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return CreatedAtAction(
            nameof(UsersController.GetUserById),
            "Users",
            new { id = result.Value!.UserId },
            result.Value);
    }

    /// <summary>
    /// Promotes a user to Administrator.
    /// </summary>
    [HttpPost("{id:long}/promote")]
    public async Task<IActionResult> AdminUser(ulong id, CancellationToken cancellationToken)
    {
        var request = new ChangeUserRoleCommand
        (
            ActingUserId: User.GetUserId(),
            TargetUserId: id,
            NewRole: AppRole.Administrator
        );

        var result = await changeUserRoleHandler.Handle(request, cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return NoContent();
    }

    /// <summary>
    /// Sets a member's staff rank (Administrator, Onyx, Zenyte or Deputy Owner), or Member to remove it.
    /// Only the Owner can. Site Administrator can only be assigned by a Site Administrator.
    /// </summary>
    [HttpPut("{id:long}/role")]
    public async Task<IActionResult> SetRole(ulong id, [FromBody] SetRoleDto request, CancellationToken cancellationToken)
    {
        var command = new ChangeUserRoleCommand(User.GetUserId(), id, request.Role);

        var result = await changeUserRoleHandler.Handle(command, cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return NoContent();
    }

    /// <summary>
    /// Removes administrative privileges from a user.
    /// </summary>
    [HttpPost("{id:long}/demote")]
    public async Task<IActionResult> DeAdminUser(ulong id, CancellationToken cancellationToken)
    {
        var request = new ChangeUserRoleCommand
        (
            ActingUserId: User.GetUserId(),
            TargetUserId: id,
            NewRole: AppRole.Member
        );

        var result = await changeUserRoleHandler.Handle(request, cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return NoContent();
    }

    /// <summary>
    /// Deactivates a clan member.
    /// </summary>
    [HttpPost("{id:long}/deactivate")]
    public async Task<IActionResult> DeactivateUser(ulong id, CancellationToken cancellationToken)
    {
        var request = new DeactivateUserRequest(User.GetUserId(), id);

        var result = await deactivateUserHandler.Handle(request, cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return NoContent();
    }

    /// <summary>
    /// Reactivates a previously deactivated clan member.
    /// </summary>
    [HttpPost("{id:long}/reactivate")]
    public async Task<IActionResult> ReactivateUser(ulong id, CancellationToken cancellationToken)
    {
        var request = new ReactivateUserRequest(User.GetUserId(), id);

        var result = await reactivateUserHandler.Handle(request, cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return NoContent();
    }

    /// <summary>
    /// A member's sign-in name and the history of its changes, newest first.
    /// </summary>
    [HttpGet("{id:long}/sign-in-name")]
    public async Task<ActionResult<GetMemberSignInNameResponse>> GetSignInName(ulong id, CancellationToken cancellationToken)
    {
        var result = await getMemberSignInNameHandler.Handle(new GetMemberSignInNameQuery(id), cancellationToken);

        return result.Status switch
        {
            ResultStatus.Success => Ok(result.Value),
            ResultStatus.NotFound => NotFound(result.Error),
            _ => BadRequest(result.Error)
        };
    }

    /// <summary>
    /// Changes a member's sign-in name. The member must rank below the acting staff member; their
    /// password is left as it is.
    /// </summary>
    [HttpPut("{id:long}/sign-in-name")]
    public async Task<IActionResult> ChangeSignInName(ulong id, [FromBody] SignInNameDto request, CancellationToken cancellationToken)
    {
        var command = new ChangeMemberSignInNameCommand(User.GetUserId(), id, request.SignInName);

        var result = await changeMemberSignInNameHandler.Handle(command, cancellationToken);

        return result.Status switch
        {
            ResultStatus.Success => NoContent(),
            ResultStatus.NotFound => NotFound(result.Error),
            _ => BadRequest(result.Error)
        };
    }

    /// <summary>
    /// Resets a member's password to a new temporary one, returned once, which they must change at
    /// their next sign-in. The member must rank below the acting staff member; their sign-in name is
    /// left as it is. The member is DMed the password; staff only see it when that DM fails.
    /// </summary>
    [HttpPost("{id:long}/reset-password")]
    public async Task<ActionResult<ResetMemberPasswordResponse>> ResetPassword(ulong id, CancellationToken cancellationToken)
    {
        var result = await resetMemberPasswordHandler.Handle(new ResetMemberPasswordCommand(User.GetUserId(), id), cancellationToken);

        return result.Status switch
        {
            ResultStatus.Success => Ok(await DeliverAsync(id, result.Value!, cancellationToken)),
            ResultStatus.NotFound => NotFound(result.Error),
            _ => BadRequest(result.Error)
        };
    }

    private async Task<ResetMemberPasswordResponse> DeliverAsync(ulong id, ResetMemberPasswordResponse reset, CancellationToken cancellationToken)
    {
        var sent = await CredentialDirectMessage.TrySendAsync(
            discordApi, id,
            "An RNG admin has reset your password.",
            reset.SignInName, reset.TemporaryPassword!, cancellationToken);
        // Outcome only; the password never reaches a log line.
        logger.LogInformation("Password reset for member {MemberId}; credentials DM {Outcome}.", id, sent ? "sent" : "failed");

        return sent ? reset with { TemporaryPassword = null, DirectMessageSent = true } : reset;
    }
}
