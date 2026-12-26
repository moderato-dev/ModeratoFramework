using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.TwoFactor;

[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed partial class MailboxAloneWarning(
    IEnumerable<IdentityModuleFeature> features,
    ILogger<MailboxAloneWarning> logger
) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (features.Any(feature => feature.CanResetPasswordByMail))
            LogMailboxAlone(logger);

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "A mail can reset both the password (AddAccountMails) and the second step (UseMailReset): who reads "
            + "the mailbox of a user can sign in as that user. Leave one of the two out for accounts that matter")]
    private static partial void LogMailboxAlone(ILogger logger);
}
