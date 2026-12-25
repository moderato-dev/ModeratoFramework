using Azure.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.AzureCommunication.Tests;

public sealed class BuildingAnAzureMessage
{
    [Fact]
    public void It_carries_the_addresses_the_subject_and_both_versions()
    {
        var mail = new OutgoingMail("noreply@app.test", "tim@example.com", "Hello", "Hi in text")
        {
            ToName = "Tim",
            ReplyTo = "help@app.test",
            Html = "<p>Hi in html</p>",
        };

        var message = AzureCommunicationMailTransport.Build(mail);

        Assert.Equal("noreply@app.test", message.SenderAddress);
        Assert.Equal("Hello", message.Content.Subject);
        Assert.Equal("Hi in text", message.Content.PlainText);
        Assert.Equal("<p>Hi in html</p>", message.Content.Html);
        var to = Assert.Single(message.Recipients.To);
        Assert.Equal("tim@example.com", to.Address);
        Assert.Equal("Tim", to.DisplayName);
        Assert.Equal("help@app.test", Assert.Single(message.ReplyTo).Address);
    }

    [Fact]
    public void A_notification_carries_the_one_click_unsubscribe_headers_and_the_files()
    {
        var mail = new OutgoingMail("noreply@app.test", "tim@example.com", "S", "T")
        {
            ListUnsubscribe = new Uri("https://app.test/mail/unsubscribe?token=abc"),
            Attachments = [new OutgoingAttachment("invoice.pdf", "application/pdf", new byte[] { 1, 2, 3 })],
        };

        var message = AzureCommunicationMailTransport.Build(mail);

        Assert.Equal("<https://app.test/mail/unsubscribe?token=abc>", message.Headers["List-Unsubscribe"]);
        Assert.Equal("List-Unsubscribe=One-Click", message.Headers["List-Unsubscribe-Post"]);
        Assert.Equal("invoice.pdf", Assert.Single(message.Attachments).Name);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("https://x.communication.azure.com", "endpoint=https://x.communication.azure.com/;accesskey=a2V5")]
    public void It_needs_exactly_one_of_endpoint_and_connection_string(string? endpoint, string? connectionString)
    {
        var options = new AzureCommunicationOptions
        {
            Endpoint = endpoint is null ? null : new Uri(endpoint),
            ConnectionString = connectionString,
        };

        var result = new AzureCommunicationOptionsValidator().Validate(null, options);

        Assert.True(result.Failed);
    }

    [Fact]
    public void An_endpoint_without_a_credential_stops_the_start()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Moderato:Mail:AzureCommunication:Endpoint"] = "https://x.communication.azure.com",
        }).Build();
        using var provider = new ServiceCollection()
            .AddModeratoMailAzureCommunication(configuration)
            .BuildServiceProvider();

        var failure = Assert.Throws<InvalidOperationException>(provider.GetRequiredService<IMailTransport>);

        Assert.Contains("TokenCredential", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_connection_string_or_an_endpoint_with_a_credential_gives_the_azure_provider()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Moderato:Mail:AzureCommunication:Endpoint"] = "https://x.communication.azure.com",
        }).Build();
        using var provider = new ServiceCollection()
            .AddSingleton<TokenCredential>(new StaticCredential())
            .AddModeratoMailAzureCommunication(configuration)
            .BuildServiceProvider();

        var transport = provider.GetRequiredService<IMailTransport>();

        Assert.Equal("azure", transport.Provider);
        Assert.False(transport.IsDevCatcher);
    }

    private sealed class StaticCredential : TokenCredential
    {
        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            new("t", DateTimeOffset.MaxValue);

        public override ValueTask<AccessToken> GetTokenAsync(
            TokenRequestContext requestContext,
            CancellationToken cancellationToken) => new(GetToken(requestContext, cancellationToken));
    }
}
