using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail;

// No default provider: the app does not start until it chooses one.
internal sealed class MailTransportCheck(
    IServiceProvider services
) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (services.GetService<IMailTransport>() is null)
        {
            throw new InvalidOperationException(
                "No mail provider is chosen: add one provider package (SMTP or Azure Communication Services), or "
                + "register your own IMailTransport. There is no default.");
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
