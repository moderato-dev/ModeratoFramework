using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.ServiceDefaults;

namespace Moderato.Modules.Identity.AccountMail;

internal static class AccountMailEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/account/forgot-password",
            async ([FromBody] ForgotPasswordRequest request, [FromServices] AccountMails mails) =>
            {
                await mails.RequestPasswordResetAsync(request.Email);
                return TypedResults.NoContent();
            })
           .WithName("ForgotPassword")
           .WithSummary("Mails a local account a link to choose a new password; same answer for any address.")
           .AllowAnonymous()
           .RequireRateLimiting(ModeratoPolicies.StrictRateLimit)
           .Audited("audit.identity.password-reset-requested")
           .ProducesValidationProblem();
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

                await mails.RequestEmailChangeAsync(userId, request.NewEmail);
                return TypedResults.NoContent();
            })
           .WithName("ChangeEmail")
           .WithSummary("Mails the new address a link; the account keeps its address until the link is opened.")
           .RequireAuthorization()
           .RequireRateLimiting(ModeratoPolicies.StrictRateLimit)
           .Audited("audit.identity.email-change-requested")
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
