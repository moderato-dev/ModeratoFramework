using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Auditing.Abstractions;
using Moderato.Mail;
using Moderato.Mail.Abstractions;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Results;

namespace Moderato.Modules.Identity.AccountMail;

internal sealed class AccountMails(
    UserManager<IdentityModuleUser> users,
    IMail mail,
    IOptions<MailOptions> mailOptions,
    IOptions<AccountMailOptions> options,
    ISecurityEventRecorder events,
    IServiceProvider services,
    IAuditScopeFactory audits
)
{
    // The answer is the same for an unknown address: nobody learns who has an account.
    public async Task RequestPasswordResetAsync(string email, HttpRequest request)
    {
        using var audit = audits.Begin("audit.identity.password-reset-requested");

        // Two accounts can share an address (a provider and a local one): every enabled local account gets its mail.
        foreach (var user in await WithEmailAsync(email))
        {
            if (!await IsLocalAsync(user))
                continue;

            var token = await users.GeneratePasswordResetTokenAsync(user);
            mail.To(RecipientOf(user, user.Email!))
                .UseTemplate(new ResetPasswordMail(
                    user.DisplayName,
                    LinkTo(request, options.Value.ResetPasswordPath, ("userId", Id(user)), ("token", token))))
                .Queue();
            await Save(user);
        }
    }

    public async Task<Result<ResetPasswordError>> ResetPasswordAsync(ResetPasswordRequest request)
    {
        using var audit = audits.Begin("audit.identity.password-reset");

        if (await users.FindByIdAsync(Id(request.UserId)) is not { } user || !await IsLocalAsync(user))
            return new InvalidLinkError();

        user.HasOneTimePassword = false;
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        var result = await users.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (result.Succeeded)
        {
            var id = Id(user);
            await events.RecordAsync(
                new SecurityEvent(SecurityEventKeys.PasswordChanged)
                {
                    AccountUserId = id,
                    UserId = id,
                    TenantId = services.GetService<ITenantContext>()?.TenantId?.Value,
                },
                CancellationToken.None);
            return new Success();
        }

        if (result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.InvalidToken)))
            return new InvalidLinkError();

        return result.ToNewPasswordRefused();
    }

    public async Task RequestEmailChangeAsync(Guid userId, string newEmail, HttpRequest request)
    {
        using var audit = audits.Begin("audit.identity.email-change-requested");

        if (await users.FindByIdAsync(Id(userId)) is not { } user || !await IsLocalAsync(user))
            return;

        // The address of another account gets no mail and the page cannot tell: nobody learns who has an account.
        if (await IsTakenAsync(newEmail, user.Id))
            return;

        var token = await users.GenerateChangeEmailTokenAsync(user, newEmail);
        mail.To(RecipientOf(user, newEmail))
            .UseTemplate(new ConfirmNewEmailMail(
                user.DisplayName,
                LinkTo(
                    request,
                    options.Value.ConfirmEmailPath,
                    ("userId", Id(user)),
                    ("newEmail", newEmail),
                    ("token", token))))
            .Queue();
        await Save(user);
    }

    public async Task<Result<InvalidLinkError>> ConfirmEmailChangeAsync(ConfirmEmailChangeRequest request)
    {
        using var audit = audits.Begin("audit.identity.email-changed");

        if (await users.FindByIdAsync(Id(request.UserId)) is not { } user || !await IsLocalAsync(user))
            return new InvalidLinkError();

        // Free when asked is not free when confirmed: another account may have taken it since.
        if (await IsTakenAsync(request.NewEmail, user.Id))
            return new InvalidLinkError();

        // Who signs in with the address goes on doing so with the new one; ChangeEmailAsync saves both, or nothing.
        if (users.NormalizeName(user.UserName) == users.NormalizeName(user.Email))
            user.UserName = request.NewEmail;

        var result = await users.ChangeEmailAsync(user, request.NewEmail, request.Token);
        return result.Succeeded ? new Success() : new InvalidLinkError();
    }

    private async Task<List<IdentityModuleUser>> WithEmailAsync(string email)
    {
        var normalized = users.NormalizeEmail(email);
        return await users.Users.Where(user => user.NormalizedEmail == normalized).ToListAsync();
    }

    private async Task<bool> IsTakenAsync(string email, Guid ownId) =>
        (await WithEmailAsync(email)).Any(user => user.Id != ownId)
        || (await users.FindByNameAsync(email) is { } named && named.Id != ownId);

    public async Task<bool> IsLocalAsync(Guid userId) =>
        await users.FindByIdAsync(Id(userId)) is { } user && await IsLocalAsync(user);

    private async Task<bool> IsLocalAsync(IdentityModuleUser user) =>
        user.IsEnabled && !user.IsEmailFromProvider && await users.HasPasswordAsync(user);

    // Saves the user so that the mail leaves with the outbox of this transaction.
    private async Task Save(IdentityModuleUser user)
    {
        var saved = await users.UpdateAsync(user);
        if (!saved.Succeeded)
        {
            throw new InvalidOperationException(
                "The mail was not saved: " + string.Join(", ", saved.Errors.Select(error => error.Code)) + ".");
        }
    }

    private static MailRecipient RecipientOf(IdentityModuleUser user, string address) =>
        MailRecipient.User(Id(user), address, user.DisplayName);

    private static string Id(IdentityModuleUser user) => Id(user.Id);

    private static string Id(Guid id) => id.ToString(null, CultureInfo.InvariantCulture);

    private string LinkTo(HttpRequest request, string path, params (string Key, string Value)[] query) =>
        AccountLinks.In(request, AccountLinks.AppUrlOf(mailOptions.Value), path).AbsoluteUri
        + "?" + string.Join('&', query.Select(pair => pair.Key + "=" + Uri.EscapeDataString(pair.Value)));
}
