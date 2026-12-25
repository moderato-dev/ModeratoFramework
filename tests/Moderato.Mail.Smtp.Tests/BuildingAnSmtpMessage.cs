using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Smtp.Tests;

public sealed class BuildingAnSmtpMessage
{
    [Fact]
    public void It_carries_the_addresses_the_subject_and_both_versions()
    {
        var mail = new OutgoingMail("noreply@app.test", "tim@example.com", "Hello", "Hi in text")
        {
            FromName = "App",
            ToName = "Tim",
            ReplyTo = "help@app.test",
            Html = "<p>Hi in html</p>",
        };

        var message = SmtpMailTransport.Build(mail);

        Assert.Equal("Hello", message.Subject);
        Assert.Equal("noreply@app.test", message.From.Mailboxes.Single().Address);
        Assert.Equal("App", message.From.Mailboxes.Single().Name);
        Assert.Equal("tim@example.com", message.To.Mailboxes.Single().Address);
        Assert.Equal("help@app.test", message.ReplyTo.Mailboxes.Single().Address);
        Assert.Equal("Hi in text", message.TextBody?.Trim());
        Assert.Equal("<p>Hi in html</p>", message.HtmlBody);
    }

    [Fact]
    public void A_plain_mail_has_no_html_part()
    {
        var message = SmtpMailTransport.Build(new OutgoingMail("a@app.test", "b@app.test", "S", "T"));

        Assert.Null(message.HtmlBody);
        Assert.Empty(message.ReplyTo);
    }

    [Fact]
    public void A_missing_host_stops_the_start()
    {
        var result = new SmtpOptionsValidator().Validate(null, new SmtpOptions());

        Assert.Contains("Host", result.FailureMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void A_user_name_without_a_password_stops_the_start()
    {
        var result = new SmtpOptionsValidator().Validate(null, new SmtpOptions { Host = "h", UserName = "u" });

        Assert.Contains("Password", result.FailureMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void The_provider_binds_from_configuration_and_is_a_catcher_only_when_chosen()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Moderato:Mail:Smtp:Host"] = "localhost",
            ["Moderato:Mail:Smtp:Port"] = "1025",
            ["Moderato:Mail:Smtp:Security"] = "None",
            ["Moderato:Mail:Smtp:IsDevCatcher"] = "true",
        }).Build();
        using var provider = new ServiceCollection().AddModeratoMailSmtp(configuration).BuildServiceProvider();

        var transport = provider.GetRequiredService<IMailTransport>();
        var options = provider.GetRequiredService<IOptions<SmtpOptions>>().Value;

        Assert.Equal("smtp", transport.Provider);
        Assert.True(transport.IsDevCatcher);
        Assert.Equal(1025, options.Port);
        Assert.Equal(MailKit.Security.SecureSocketOptions.None, options.Security);
    }
}
