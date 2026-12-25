using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Tests;

public sealed class ProtectingRecipients
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task A_recipient_outside_the_list_gets_nothing_and_the_test_mailbox_gets_the_mail()
    {
        var harness = new Harness(Protected());

        await harness.SendAsync("customer@client.com");

        var sent = Assert.Single(harness.Transport.Sent);
        Assert.Equal("test@app.test", sent.To);
        Assert.Equal("[to: customer@client.com] Hello", sent.Subject);
        Assert.DoesNotContain(harness.Transport.Sent, m => m.To == "customer@client.com");
    }

    [Theory]
    [InlineData("tim@own.test")]
    [InlineData("anyone@Domain.Test")]
    public async Task A_listed_address_or_domain_gets_the_mail_normally(string address)
    {
        var harness = new Harness(Protected());

        await harness.SendAsync(address);

        var sent = Assert.Single(harness.Transport.Sent);
        Assert.Equal(address, sent.To);
        Assert.Equal("Hello", sent.Subject);
    }

    [Fact]
    public async Task Without_protection_every_recipient_gets_the_mail()
    {
        var harness = new Harness(new MailProtection());

        await harness.SendAsync("customer@client.com");

        Assert.Equal("customer@client.com", Assert.Single(harness.Transport.Sent).To);
    }

    [Fact]
    public void Listed_addresses_without_a_test_mailbox_fail_the_options()
    {
        var options = Valid();
        options.Protection.AllowedDomains.Add("domain.test");

        Assert.Contains("TestMailbox", Validate(options), StringComparison.Ordinal);
    }

    [Fact]
    public void A_test_mailbox_and_send_to_everyone_together_fail_the_options()
    {
        var options = Valid();
        options.Protection.TestMailbox = "test@app.test";
        options.Protection.IsSendingToEveryone = true;

        Assert.Contains("choose one", Validate(options), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Development", false, false, false, true)]
    [InlineData("Staging", false, false, false, true)]
    [InlineData("Staging", false, true, false, false)]
    [InlineData("Staging", false, false, true, false)]
    [InlineData("Development", true, false, false, false)]
    [InlineData("Production", false, false, false, false)]
    public async Task Outside_production_a_real_provider_does_not_start_without_a_choice(
        string environment,
        bool isCatcher,
        bool hasTestMailbox,
        bool isEveryone,
        bool isFailing)
    {
        var options = Valid();
        options.Protection.TestMailbox = hasTestMailbox ? "test@app.test" : null;
        options.Protection.IsSendingToEveryone = isEveryone;
        var services = new ServiceCollection()
            .AddSingleton<IMailTransport>(new RecordingTransport { IsDevCatcher = isCatcher })
            .BuildServiceProvider();
        var check = new MailTransportCheck(
            services,
            new MailTemplates([]),
            new Environment(environment),
            Options.Create(options));

        if (isFailing)
        {
            var failure = Assert.Throws<InvalidOperationException>(
                () => { _ = check.StartAsync(TestContext.Current.CancellationToken); });
            Assert.Contains("Protection", failure.Message, StringComparison.Ordinal);
        }
        else
        {
            await check.StartAsync(TestContext.Current.CancellationToken);
        }
    }

    private static MailProtection Protected()
    {
        var protection = new MailProtection { TestMailbox = "test@app.test" };
        protection.AllowedAddresses.Add("tim@own.test");
        protection.AllowedDomains.Add("domain.test");
        return protection;
    }

    private static MailOptions Valid() => new()
    {
        AppName = "Test App",
        AppUrl = new Uri("https://app.test"),
        System = new SenderProfile("noreply@app.test"),
    };

    private static string Validate(MailOptions options) =>
        new MailOptionsValidator().Validate(null, options).FailureMessage ?? "";

    private sealed record Hello : IMailTemplate<Hello>
    {
        public static string Name => "app.hello";

        public static string Description => "Test.";

        public MailContent Render(MailContext context) => new("Hello", "Hi");
    }

    private sealed class Environment(
        string name
    ) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "app";

        public string ContentRootPath { get; set; } = "/";

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class Harness
    {
        private readonly MailDelivery _delivery;

        public Harness(MailProtection protection)
        {
            var options = Valid();
            options.Protection.TestMailbox = protection.TestMailbox;
            foreach (var address in protection.AllowedAddresses)
                options.Protection.AllowedAddresses.Add(address);

            foreach (var domain in protection.AllowedDomains)
                options.Protection.AllowedDomains.Add(domain);
            var wrapped = Options.Create(options);
            var clock = new FakeClock(Now);
            _delivery = new MailDelivery(
                new ReversibleVault(),
                new MailTemplates([new MailTemplateRegistration(Hello.Name, typeof(Hello), null)]),
                new RecordingRenderer(),
                Transport,
                new MailThrottle(wrapped, clock),
                [],
                wrapped,
                clock,
                new RecordingLogger<MailDelivery>(new LogLines()));
        }

        public RecordingTransport Transport { get; } = new();

        public Task<MailDeliveryResult> SendAsync(string address) =>
            _delivery.DeliverAsync(
                new ReversibleVault().Protect(JsonSerializer.Serialize(new QueuedMail(
                    Hello.Name,
                    JsonSerializer.Serialize(new Hello()),
                    MailRecipient.User("u1", address, "Tim"),
                    MailSender.System,
                    Now))),
                TestContext.Current.CancellationToken);
    }
}
