using System.Text;
using Microsoft.Extensions.Logging;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Tests;

internal sealed class ReversibleVault : IMailVault
{
    public string Protect(string plain) => "enc:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(plain));

    public string Unprotect(string protectedText) =>
        protectedText.StartsWith("enc:", StringComparison.Ordinal)
            ? Encoding.UTF8.GetString(Convert.FromBase64String(protectedText[4..]))
            : throw new InvalidOperationException("not encrypted");
}

internal sealed class RecordingTransport : IMailTransport
{
    public string Provider => "test";

    public bool IsDevCatcher { get; set; }

    public List<OutgoingMail> Sent { get; } = [];

    public Exception? Failure { get; set; }

    public Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken)
    {
        if (Failure is not null)
            throw Failure;

        Sent.Add(mail);
        return Task.CompletedTask;
    }
}

internal sealed class RecordingRenderer : IMailRenderer
{
    public List<MailContext> Contexts { get; } = [];

    public Task<MailContent> RenderAsync(
        IMailTemplate mailType,
        MailContext context,
        CancellationToken cancellationToken)
    {
        Contexts.Add(context);
        return Task.FromResult(mailType.Render(context));
    }
}

internal sealed class FakeClock(
    DateTimeOffset now
) : TimeProvider
{
    private DateTimeOffset _now = now;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}

internal sealed class LogLines
{
    public List<string> Lines { get; } = [];
}

internal sealed class RecordingLogger<T>(
    LogLines lines
) : ILogger<T>
{
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter) => lines.Lines.Add(formatter(state, exception));
}
