using Moderato.Modules.Identity.Infrastructure.Database;
using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Moderato.AspNetCore.Identity;
using Moderato.Mail.Abstractions;
using Moderato.Modules.Identity.Application;

namespace Moderato.Modules.Identity.AccountMail;

internal sealed class LoginMails(
    IMail mail,
    IdentityModuleDbContext db
) : ILoginNotice,
    ILoginCodeMail
{
    // Saved by the caller, together with the login.
    public Task StageAsync(Guid userId, string name, string email, UserLoginInfo login)
    {
        mail.To(RecipientOf(userId, name, email)).UseTemplate(new LoginAddedMail(name, NameOf(login))).Queue();
        return Task.CompletedTask;
    }

    public async Task SendAsync(AppUserId user, string code, CancellationToken ct)
    {
        if (await db.Users.FindAsync([user.Value], ct) is not { Email: { } email } row)
            return;

        mail.To(RecipientOf(row.Id, row.DisplayName, email))
            .UseTemplate(new LoginCodeMail(row.DisplayName, code))
            .Queue();
        await db.SaveChangesAsync(ct);
    }

    private static MailRecipient RecipientOf(Guid userId, string name, string email) =>
        MailRecipient.User(userId.ToString(null, CultureInfo.InvariantCulture), email, name);

    // Without a name for people: the host of the provider (`scheme|issuer`).
    private static string NameOf(UserLoginInfo login) =>
        login.ProviderDisplayName
        ?? (Uri.TryCreate(login.LoginProvider.Split('|', 2)[^1], UriKind.Absolute, out var issuer)
            ? issuer.Host
            : login.LoginProvider);
}
