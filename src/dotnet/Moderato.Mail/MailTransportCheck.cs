using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail;

// No default provider: the app does not start until it chooses one.
internal sealed class MailTransportCheck(
    IServiceProvider services,
    IHostEnvironment environment,
    IOptions<MailOptions> options
) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var transport = services.GetService<IMailTransport>();
        if (transport is null)
        {
            throw new InvalidOperationException(
                "No mail provider is chosen: add one provider package (SMTP or Azure Communication Services), or "
                + "register your own IMailTransport. There is no default.");
        }

        var protection = options.Value.Protection;
        var isOpen = protection.IsOn || protection.IsSendingToEveryone;
        if (!environment.IsProduction() && !transport.IsDevCatcher && !isOpen)
        {
            throw new InvalidOperationException(
                $"Provider '{transport.Provider}' delivers real mail in the '{environment.EnvironmentName}' "
                + "environment: set Moderato:Mail:Protection:TestMailbox (others get nothing, the mailbox gets the "
                + "mail) or Moderato:Mail:Protection:IsSendingToEveryone = true. In development use Mailpit.");
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
