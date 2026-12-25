using Microsoft.Extensions.Hosting;
using Moderato.Messaging;
using Moderato.Messaging.InProcess;

namespace Moderato.Modules.Identity.AccountMail.Tests;

internal static class IdentityHost
{
    // Without the relay, which deletes what it sent: a test reads the outbox.
    public static void AddMessagingWithoutRelay(this IHostApplicationBuilder builder) =>
        builder.AddModeratoMessaging(
            messaging => messaging.UseInProcess().ConfigureRelay(relay => relay.IsEnabled = false));
}
