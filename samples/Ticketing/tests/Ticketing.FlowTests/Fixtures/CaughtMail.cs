using System.Collections.Concurrent;
using Moderato.Mail.Abstractions;

namespace Ticketing.FlowTests.Fixtures;

public sealed class CaughtMail : IMailTransport
{
    private readonly ConcurrentQueue<OutgoingMail> _mails = new();

    public string Provider => "caught";

    public bool IsDevCatcher => true;

    public Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken)
    {
        _mails.Enqueue(mail);
        return Task.CompletedTask;
    }

    public OutgoingMail? LastTo(string address) => _mails.LastOrDefault(mail => mail.To == address);
}
