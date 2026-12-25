using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using MailKit.Security;
using Microsoft.Extensions.Options;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Smtp.Tests;

// Mailpit (ADR-0070): catches every mail; its API lets a test read what was sent.
public sealed class Mailpit : IAsyncLifetime
{
    private const ushort SmtpPort = 1025;
    private const ushort ApiPort = 8025;

    private readonly IContainer _container = new ContainerBuilder("axllent/mailpit:v1.30.0")
        .WithPortBinding(SmtpPort, assignRandomHostPort: true)
        .WithPortBinding(ApiPort, assignRandomHostPort: true)
        .WithWaitStrategy(
            Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request.ForPort(ApiPort).ForPath("/livez")))
        .Build();

    public string Host => _container.Hostname;

    public int Smtp => _container.GetMappedPublicPort(SmtpPort);

    public HttpClient Api =>
        new() { BaseAddress = new Uri($"http://{Host}:{_container.GetMappedPublicPort(ApiPort)}") };

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}

[Trait("Category", "mail")]
public sealed class SendingThroughMailpit(
    Mailpit mailpit
) : IClassFixture<Mailpit>
{
    [Fact]
    public async Task A_mail_sent_over_smtp_is_readable_through_the_mailpit_api()
    {
        var transport = new SmtpMailTransport(Options.Create(new SmtpOptions
        {
            Host = mailpit.Host,
            Port = mailpit.Smtp,
            Security = SecureSocketOptions.None,
            IsDevCatcher = true,
        }));

        await transport.SendAsync(
            new OutgoingMail("noreply@app.test", "tim@example.com", "Reset your password", "Use the link.")
            {
                Html = "<p>Use the link.</p>",
            },
            TestContext.Current.CancellationToken);

        using var api = mailpit.Api;
        var inbox = await api.GetFromJsonAsync<JsonElement>("/api/v1/messages", TestContext.Current.CancellationToken);
        var message = inbox.GetProperty("messages").EnumerateArray()
            .Single(m => m.GetProperty("Subject").GetString() == "Reset your password");
        Assert.Equal("tim@example.com", message.GetProperty("To")[0].GetProperty("Address").GetString());
        Assert.Equal("noreply@app.test", message.GetProperty("From").GetProperty("Address").GetString());
    }
}
