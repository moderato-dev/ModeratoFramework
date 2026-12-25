using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.ServiceDefaults;

namespace Moderato.Modules.Identity.AccountMail;

internal static class AccountMailEndpoints
{
    // Longer than the work takes: the time of the answer does not tell whether there is an account.
    private static readonly TimeSpan AnswerTime = TimeSpan.FromSeconds(1);

    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/account/forgot-password",
            async ([FromBody] ForgotPasswordRequest request, [FromServices] AccountMails mails,
                   HttpContext context) =>
            {
                await Task.WhenAll(
                    mails.RequestPasswordResetAsync(request.Email, context.Request),
                    Task.Delay(AnswerTime));
                return TypedResults.NoContent();
            })
           .WithName("ForgotPassword")
           .WithSummary("Mails a local account a link to choose a new password; same answer for any address.")
           .AllowAnonymous()
           .RequireRateLimiting(ModeratoPolicies.StrictRateLimit)
           .Audited("audit.identity.password-reset-requested")
           .ProducesValidationProblem();
        app.MapGet("/account/reset-password",
            ([FromServices] IOptions<IdentityOptions> options) => TypedResults.Ok(options.Value.Password.ToRules()))
           .WithName("GetResetPasswordRules")
           .WithSummary("What a new password must have, for the page of the link.")
           .AllowAnonymous();
        app.MapPost("/account/reset-password",
            ([FromBody] ResetPasswordRequest request, [FromServices] AccountMails mails) =>
                mails.ResetPasswordAsync(request).ToNoContent(error => error switch
                {
                    NewPasswordRefusedError e => Problems.Validation(e, nameof(ResetPasswordRequest.NewPassword)),
                    _ => Problems.From(error),
                }))
           .WithName("ResetPassword")
           .WithSummary("Chooses a new password with the link of the mail, which ends every session of the user.")
           .AllowAnonymous()
           .RequireRateLimiting(ModeratoPolicies.StrictRateLimit)
           .Audited("audit.identity.password-reset")
           .ProducesValidationProblem();
        app.MapPost("/account/email",
            async ([FromBody] ChangeEmailRequest request, [FromServices] AccountMails mails,
                   [FromServices] SignInManager<IdentityModuleUser> signIn, HttpContext context) =>
            {
                var userId = Guid.Parse(context.User.FindFirst("sub")?.Value ?? "");
                if (await signIn.UserManager.FindByIdAsync(userId.ToString()) is not { } user
                    || !await mails.IsLocalAsync(userId))
                {
                    return Problems.From(new EmailNotChangeableError());
                }

                var check = await signIn.CheckPasswordSignInAsync(
                    user,
                    request.CurrentPassword,
                    lockoutOnFailure: true);
                if (!check.Succeeded)
                {
                    return Problems.Validation(
                        new WrongPasswordError(),
                        nameof(ChangeEmailRequest.CurrentPassword));
                }

                await Task.WhenAll(
                    mails.RequestEmailChangeAsync(userId, request.NewEmail, context.Request),
                    Task.Delay(AnswerTime));
                return TypedResults.NoContent();
            })
           .WithName("ChangeEmail")
           .WithSummary("Mails the new address a link; the account keeps its address until the link is opened.")
           .RequireAuthorization()
           .RequireRateLimiting(ModeratoPolicies.StrictRateLimit)
           .Audited("audit.identity.email-change-requested")
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        app.MapPost("/account/email/confirm",
            ([FromBody] ConfirmEmailChangeRequest request, [FromServices] AccountMails mails) =>
                mails.ConfirmEmailChangeAsync(request).ToNoContent(error => Problems.From(error)))
           .WithName("ConfirmEmailChange")
           .WithSummary("Makes the new address the account's address with the link of the mail.")
           .AllowAnonymous()
           .RequireRateLimiting(ModeratoPolicies.StrictRateLimit)
           .Audited("audit.identity.email-changed")
           .ProducesValidationProblem();
    }
}
