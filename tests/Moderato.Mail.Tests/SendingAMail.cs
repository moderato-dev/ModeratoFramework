using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Moderato.Mail.Abstractions;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Mail.Tests;

public sealed class SendingAMail
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);
    private static readonly MailRecipient Tim = MailRecipient.User("u1", "tim@example.com", "Tim")
        with
    { TimeZone = "Europe/Brussels" };

    [Fact]
    public async Task It_sends_the_mail_written_at_send_time_from_the_system_profile()
    {
        var mail = new Harness();

        var result = await mail.SendAsync(Queued(new Welcome("Hello")));

        Assert.Equal(MailDeliveryStatus.Sent, result.Status);
        var sent = Assert.Single(mail.Transport.Sent);
        Assert.Equal("noreply@app.test", sent.From);
        Assert.Equal("tim@example.com", sent.To);
        Assert.Equal("Welcome Tim (en)", sent.Subject);
    }

    [Fact]
    public async Task The_context_variables_are_always_available()
    {
        var mail = new Harness();

        await mail.SendAsync(Queued(new Welcome("x")));

        var context = Assert.Single(mail.Renderer.Contexts);
        Assert.Equal("Test App", context.App.Name);
        Assert.Equal("Tim", context.Recipient.DisplayName);
        Assert.Equal("Europe/Brussels", context.Recipient.TimeZone);
        Assert.Equal("https://app.test/sign-in", context.Links.SignIn.ToString());
        Assert.Equal("https://app.test/", context.Links.Home.ToString());
        Assert.Null(context.Links.NotificationPreferences);
        Assert.Equal(Now, context.SendDate);
        Assert.Equal("system", context.Sender.Profile);
    }

    [Fact]
    public async Task The_links_carry_the_address_of_the_tenant()
    {
        var mail = new Harness(tenantLinks: new PathLinks(), preferencesPath: "/account/notifications");

        await mail.SendAsync(Queued(new Welcome("x")) with { TenantId = Guid.NewGuid() });
        await mail.SendAsync(Queued(new Welcome("x")));

        var (inTenant, inApp) = (mail.Renderer.Contexts[0].Links, mail.Renderer.Contexts[1].Links);
        Assert.Equal("https://app.test/t/acme/", inTenant.Home.ToString());
        Assert.Equal("https://app.test/t/acme/account", inTenant.Account.ToString());
        Assert.Equal("https://app.test/t/acme/account/notifications", inTenant.NotificationPreferences?.ToString());
        Assert.Equal("https://app.test/", inApp.Home.ToString());
    }

    [Fact]
    public async Task The_tenant_variables_come_from_the_tenant_source()
    {
        var tenant = new MailTenant(Guid.NewGuid(), "Acme", "acme");
        var mail = new Harness(tenants: new FixedTenants(tenant));

        await mail.SendAsync(Queued(new Welcome("x")) with { TenantId = tenant.Id });

        Assert.Equal("acme", mail.Renderer.Contexts.Single().Tenant?.Slug);
    }

    [Theory]
    [InlineData("de", "fr", "nl", "de")]
    [InlineData(null, "fr", "nl", "fr")]
    [InlineData(null, null, "nl", "nl")]
    [InlineData(null, null, null, "en")]
    public async Task The_builder_overrides_the_template_which_overrides_the_recipient_language(
        string? builder,
        string? template,
        string? resolved,
        string expected)
    {
        var mail = new Harness(languages: [new FixedLanguage("user", resolved)]);

        await mail.SendAsync(Queued(new Welcome("x", template)) with { Language = builder });

        Assert.Equal(expected, mail.Renderer.Contexts.Single().Recipient.Language);
    }

    [Fact]
    public async Task The_language_resolver_of_the_kind_of_recipient_is_used()
    {
        var mail = new Harness(languages: [new FixedLanguage("user", "nl"), new FixedLanguage("customer", "fr")]);

        await mail.SendAsync(Queued(new Welcome("x")) with { Recipient = Tim with { Kind = "customer" } });

        Assert.Equal("fr", mail.Renderer.Contexts.Single().Recipient.Language);
    }

    [Fact]
    public async Task A_named_profile_has_its_own_from_and_reply_to()
    {
        var mail = new Harness();

        await mail.SendAsync(Queued(new Welcome("x")) with { Sender = MailSender.Named("support") });

        var sent = mail.Transport.Sent.Single();
        Assert.Equal("support@app.test", sent.From);
        Assert.Equal("Support", sent.FromName);
        Assert.Equal("help@app.test", sent.ReplyTo);
    }

    [Fact]
    public async Task On_behalf_of_a_user_that_user_is_only_the_reply_to_never_the_from()
    {
        var mail = new Harness();
        var boss = MailRecipient.User("u2", "boss@example.com", "Bob");

        await mail.SendAsync(Queued(new Welcome("x")) with { Sender = MailSender.OnBehalfOf(boss) });

        var sent = mail.Transport.Sent.Single();
        Assert.Equal("noreply@app.test", sent.From);
        Assert.Equal("Bob via Test App", sent.FromName);
        Assert.Equal("boss@example.com", sent.ReplyTo);
    }

    [Fact]
    public async Task An_unknown_profile_is_a_failure_without_mail_data()
    {
        var mail = new Harness();

        var failure = await Assert.ThrowsAsync<MailSendException>(
            () => mail.SendAsync(Queued(new Welcome("x")) with { Sender = MailSender.Named("billing") }));

        Assert.DoesNotContain("tim@example.com", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_mail_that_is_too_late_is_dropped_and_logged()
    {
        var mail = new Harness();

        var result = await mail.SendAsync(Queued(new Welcome("x")) with { LatestSendAt = Now.AddMinutes(-1) });

        Assert.Equal(MailDeliveryStatus.Dropped, result.Status);
        Assert.Empty(mail.Transport.Sent);
        Assert.Contains(mail.Logs.Lines, line => line.Contains("too late", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_mail_before_its_latest_send_time_is_sent()
    {
        var mail = new Harness();

        var result = await mail.SendAsync(Queued(new Welcome("x")) with { LatestSendAt = Now.AddMinutes(1) });

        Assert.Equal(MailDeliveryStatus.Sent, result.Status);
    }

    [Fact]
    public async Task A_failing_provider_gives_an_error_and_a_log_without_the_mail_data()
    {
        var mail = new Harness
        {
            Transport = { Failure = new IOException("550 rejected tim@example.com secret-link") },
        };

        var failure = await Assert.ThrowsAsync<MailSendException>(
            () => mail.SendAsync(Queued(new Welcome("secret-link"))));

        Assert.Contains("IOException", failure.Message, StringComparison.Ordinal);
        Assert.Null(failure.InnerException);
        Assert.DoesNotContain(mail.Logs.Lines, line => line.Contains("tim@example.com", StringComparison.Ordinal)
            || line.Contains("secret-link", StringComparison.Ordinal));
        Assert.DoesNotContain("tim@example.com", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_waiting_mail_that_cannot_be_decrypted_fails_without_data()
    {
        var mail = new Harness();

        var failure = await Assert.ThrowsAsync<MailSendException>(
            () => mail.Delivery.DeliverAsync("garbage", TestContext.Current.CancellationToken));

        Assert.Contains("cannot be read", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task It_keeps_within_the_limit_per_tenant_and_provider()
    {
        var mail = new Harness(maxPerMinute: 2);
        var acme = Guid.NewGuid();
        var other = Guid.NewGuid();

        var first = await mail.SendAsync(Queued(new Welcome("x")) with { TenantId = acme });
        var second = await mail.SendAsync(Queued(new Welcome("x")) with { TenantId = acme });
        var third = await mail.SendAsync(Queued(new Welcome("x")) with { TenantId = acme });
        var otherTenant = await mail.SendAsync(Queued(new Welcome("x")) with { TenantId = other });

        Assert.Equal(
            [MailDeliveryStatus.Sent, MailDeliveryStatus.Sent, MailDeliveryStatus.Throttled, MailDeliveryStatus.Sent],
            [first.Status, second.Status, third.Status, otherTenant.Status]);
        Assert.Equal(TimeSpan.FromMinutes(1), third.RetryAfter);
        Assert.Equal(3, mail.Transport.Sent.Count);
    }

    [Fact]
    public async Task The_limit_is_free_again_in_the_next_minute()
    {
        var mail = new Harness(maxPerMinute: 1);
        await mail.SendAsync(Queued(new Welcome("x")));
        mail.Clock.Advance(TimeSpan.FromMinutes(1));

        var result = await mail.SendAsync(Queued(new Welcome("x")));

        Assert.Equal(MailDeliveryStatus.Sent, result.Status);
    }

    [Fact]
    public void The_options_need_the_app_name_url_and_one_sender()
    {
        var result = new MailOptionsValidator().Validate(null, new MailOptions());

        Assert.True(result.Failed);
        Assert.Contains("AppName", result.FailureMessage, StringComparison.Ordinal);
        Assert.Contains("AppUrl", result.FailureMessage, StringComparison.Ordinal);
        Assert.Contains("System", result.FailureMessage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("UnsubscribeScope", "Everything")]
    [InlineData("MaxMailsPerMinute", "ten")]
    [InlineData("MaxAttempts", "5x")]
    [InlineData("FailedRetention", "a month")]
    [InlineData("Protection:IsSendingToEveryone", "yes")]
    public void An_unreadable_setting_stops_the_start(string key, string value)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [$"Moderato:Mail:{key}"] = value })
            .Build();

        var error = Assert.Throws<InvalidOperationException>(
            () => MailOptionsBinding.Bind(configuration.GetSection(MailOptions.SectionName), new MailOptions()));

        Assert.Contains($"Moderato:Mail:{key} is '{value}'", error.Message, StringComparison.Ordinal);
    }

    private static QueuedMail Queued(Welcome model) => new(
        Welcome.Name,
        JsonSerializer.Serialize(model),
        Tim,
        MailSender.System,
        Now);

    private sealed record Welcome(string Text, string? Forced = null) : IMailTemplate<Welcome>
    {
        public static string Name => "app.welcome";

        public static string Description => "Sent to a new user.";

        public string? Language => Forced;

        public MailContent Render(MailContext context) =>
            new($"Welcome {context.Recipient.DisplayName} ({context.Recipient.Language})", Text);
    }

    private sealed class Harness
    {
        public Harness(
            int maxPerMinute = 0,
            IMailRecipientLanguage[]? languages = null,
            IMailTenantSource? tenants = null,
            ITenantLinks? tenantLinks = null,
            string? preferencesPath = null)
        {
            var options = new MailOptions
            {
                AppName = "Test App",
                AppUrl = new Uri("https://app.test"),
                System = new SenderProfile("noreply@app.test"),
                MaxMailsPerMinute = maxPerMinute,
                NotificationPreferencesPath = preferencesPath,
            };
            options.Profiles["support"] = new SenderProfile("support@app.test")
            {
                DisplayName = "Support",
                ReplyTo = "help@app.test",
            };
            var wrapped = Options.Create(options);
            Delivery = new MailDelivery(
                new ReversibleVault(),
                new MailTemplates([new MailTemplateRegistration(Welcome.Name, typeof(Welcome), null)]),
                Renderer,
                Transport,
                new MailThrottle(wrapped, Clock),
                languages ?? [],
                wrapped,
                Clock,
                new RecordingLogger<MailDelivery>(Logs),
                tenants,
                tenantLinks: tenantLinks);
        }

        public RecordingTransport Transport { get; } = new();

        public RecordingRenderer Renderer { get; } = new();

        public LogLines Logs { get; } = new();

        public FakeClock Clock { get; } = new(Now);

        public MailDelivery Delivery { get; }

        public Task<MailDeliveryResult> SendAsync(QueuedMail mail) =>
            Delivery.DeliverAsync(
                new ReversibleVault().Protect(JsonSerializer.Serialize(mail)),
                TestContext.Current.CancellationToken);
    }

    private sealed class FixedLanguage(
        string kind,
        string? language
    ) : IMailRecipientLanguage
    {
        public string RecipientKind => kind;

        public Task<string?> GetLanguageAsync(MailRecipient recipient, CancellationToken cancellationToken) =>
            Task.FromResult(language);
    }

    private sealed class PathLinks : ITenantLinks
    {
        public ValueTask<string> PathOfAsync(
            TenantId tenant, string localPath, CancellationToken cancellationToken) =>
            ValueTask.FromResult("/t/acme" + localPath);

        public ValueTask<Uri> UriOfAsync(
            TenantId tenant, Uri appUrl, string localPath, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new Uri(appUrl, "/t/acme" + localPath));
    }

    private sealed class FixedTenants(
        MailTenant tenant
    ) : IMailTenantSource
    {
        public Task<MailTenant?> GetAsync(Guid tenantId, CancellationToken cancellationToken) =>
            Task.FromResult<MailTenant?>(tenant);
    }
}
