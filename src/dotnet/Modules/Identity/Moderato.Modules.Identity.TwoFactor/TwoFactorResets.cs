using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Mail.Abstractions;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.TwoFactor;

// The ways back that take the second step away: the user is out everywhere and sets up a new one.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class TwoFactorResets(
    SecondSteps steps,
    UserManager<IdentityModuleUser> users,
    TwoFactorSettings settings,
    ISecurityEventRecorder events,
    TimeProvider time,
    IServiceProvider services,
    [FromKeyedServices(IdentityModule.ModuleName)] IMail? mail = null,
    ITwoFactorPhone? phone = null
)
{
    public const string ByAdministrator = "administrator";
    public const string ByMail = "mail";
    public const string ByPhone = "phone";

    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan SendInterval = TimeSpan.FromMinutes(1);
    private const int CodeLimit = 100_000_000;

    public bool CanSend(string way, IdentityModuleUser user) => way switch
    {
        ByMail => settings.WaysBack.HasMailReset && user.Email is not null,
        ByPhone => phone is not null && user is { PhoneNumber: not null, PhoneNumberConfirmed: true },
        _ => false,
    };

    // Null: the last code is less than a minute old. The code is not stored: the caller keeps it with the sign-in.
    public async Task<string?> SendCodeAsync(string way, IdentityModuleUser user, CancellationToken ct)
    {
        var row = await steps.RowOfAsync(user, ct);
        var now = time.GetUtcNow();
        if (row.ResetCodeSentAt is { } sentAt && now - sentAt < SendInterval)
            return null;

        row.ResetCodeSentAt = now;
        var code = RandomNumberGenerator.GetInt32(CodeLimit).ToString("D8", CultureInfo.InvariantCulture);
        if (way == ByMail)
            Mail(user).UseTemplate(new TwoFactorResetCodeMail(user.DisplayName, code)).Queue();

        if (!await steps.SaveAsync(user))
            return null;

        if (way == ByPhone)
            await phone!.SendAsync(user, code, ct);

        return code;
    }

    // By: the administrator; null: the user, at the sign-in. Every passkey goes too: it can be on the lost phone.
    public async Task<bool> ResetAsync(IdentityModuleUser user, string way, string? by, CancellationToken ct)
    {
        await steps.ClearAsync(user, ct);
        await steps.RemovePasskeysAsync(user, ct);
        (await steps.RowOfAsync(user, ct)).IsSetUpRequired = true;
        if (settings.WaysBack.HasMail && user.Email is not null)
            Mail(user).UseTemplate(new TwoFactorWasResetMail(user.DisplayName)).Queue();

        // Another security stamp ends the sessions; it saves the user with all of the above.
        if (!(await users.UpdateSecurityStampAsync(user)).Succeeded)
            return false;

        await services.EndAccessAfterPasswordChangeAsync(AppUserId.From(user.Id), ct);
        var id = user.Id.ToString(null, CultureInfo.InvariantCulture);
        await events.RecordAsync(
            new SecurityEvent(SecurityEventKeys.TwoFactorReset)
            {
                AccountUserId = id,
                UserId = by ?? id,
                Parameters = new Dictionary<string, AuditValue> { ["way"] = way },
            },
            CancellationToken.None);
        return true;
    }

    private MailBuilder Mail(IdentityModuleUser user) =>
        mail!.To(MailRecipient.User(
            user.Id.ToString(null, CultureInfo.InvariantCulture),
            user.Email!,
            user.DisplayName));
}
