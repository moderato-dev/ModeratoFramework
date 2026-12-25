using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Tests;

public sealed class UnsubscribingAndAttaching
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);
    private static readonly MailRecipient Tim = MailRecipient.User("u1", "tim@example.com", "Tim");

    [Fact]
    public async Task An_optional_notification_gets_the_one_click_unsubscribe_address()
    {
        var harness = new Harness();

        await harness.SendAsync<News>();

        var sent = Assert.Single(harness.Transport.Sent);
        Assert.StartsWith(
            "https://app.test/mail/unsubscribe?token=",
            sent.ListUnsubscribe?.AbsoluteUri,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(typeof(Receipt))]
    [InlineData(typeof(SecurityAlert))]
    public async Task A_transactional_mail_and_a_required_notification_get_none(Type type)
    {
        var harness = new Harness();

        await (type == typeof(Receipt) ? harness.SendAsync<Receipt>() : harness.SendAsync<SecurityAlert>());

        Assert.Null(Assert.Single(harness.Transport.Sent).ListUnsubscribe);
    }

    [Fact]
    public async Task The_address_holds_the_recipient_and_the_mail_type_and_the_choice_of_the_app()
    {
        var harness = new Harness(MailUnsubscribeScope.AllOptional);
        await harness.SendAsync<News>();
        var address = Assert.Single(harness.Transport.Sent).ListUnsubscribe!;
        var token = Uri.UnescapeDataString(address.Query["?token=".Length..]);

        var read = harness.Tokens.TryRead(token);

        Assert.Equal(Tim, read?.Recipient);
        Assert.Equal("app.news", read?.Template);
        Assert.Equal(MailUnsubscribeScope.AllOptional, read?.Scope);
    }

    [Fact]
    public async Task The_address_holds_the_tenant_of_the_mail()
    {
        var tenant = Guid.NewGuid();
        var harness = new Harness();
        await harness.SendAsync<News>(tenant);
        var address = Assert.Single(harness.Transport.Sent).ListUnsubscribe!;

        var read = harness.Tokens.TryRead(Uri.UnescapeDataString(address.Query["?token=".Length..]));

        Assert.Equal(tenant, read?.TenantId);
    }

    [Fact]
    public async Task A_scoped_unsubscribe_handler_does_not_stop_the_start_when_scopes_are_validated()
    {
        var services = new ServiceCollection();
        services.AddScoped<IMailUnsubscribeHandler, NoHandler>();
        services.AddSingleton<IMailTransport>(new RecordingTransport { IsDevCatcher = true });
        await using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        await new MailTransportCheck(
            provider,
            new MailTemplates([Registration<News>(MailKind.Notification, false)]),
            new Hosting("Production"),
            Options.Create(new MailOptions())).StartAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public void A_changed_or_foreign_token_is_not_read()
    {
        var harness = new Harness();

        Assert.Null(harness.Tokens.TryRead("not-a-token"));
        Assert.Null(harness.Tokens.TryRead("enc:" + Convert.ToBase64String("{\"x\":1}"u8.ToArray())));
    }

    [Fact]
    public async Task A_clean_file_is_attached()
    {
        var harness = new Harness();

        var file = new MailAttachmentRef("docs", "order", "7", Guid.Parse("00000000-0000-0000-0000-000000000001"));

        await harness.SendAsync<Receipt>(file);

        var attached = Assert.Single(Assert.Single(harness.Transport.Sent).Attachments);
        Assert.Equal("invoice.pdf", attached.Name);
        Assert.Equal(3, attached.Content.Length);
    }

    [Fact]
    public async Task A_file_that_is_not_clean_stops_the_mail_so_it_is_tried_again()
    {
        var harness = new Harness();

        var failure = await Assert.ThrowsAsync<MailSendException>(
            () => harness.SendAsync<Receipt>(new MailAttachmentRef("docs", "order", "7", Guid.Empty)));

        Assert.Empty(harness.Transport.Sent);
        Assert.DoesNotContain("tim@example.com", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_optional_notification_without_an_unsubscribe_handler_stops_the_start()
    {
        var templates = new MailTemplates([Registration<News>(MailKind.Notification, false)]);
        var check = new MailTransportCheck(
            new Services(null),
            templates,
            new Hosting("Production"),
            Options.Create(new MailOptions()));

        var failure = Assert.Throws<InvalidOperationException>(
            () => { _ = check.StartAsync(TestContext.Current.CancellationToken); });

        Assert.Contains("IMailUnsubscribeHandler", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task With_a_handler_or_only_required_notifications_the_app_starts()
    {
        var handler = new NoHandler();
        await new MailTransportCheck(
            new Services(handler),
            new MailTemplates([Registration<News>(MailKind.Notification, false)]),
            new Hosting("Production"),
            Options.Create(new MailOptions())).StartAsync(TestContext.Current.CancellationToken);
        await new MailTransportCheck(
            new Services(null),
            new MailTemplates([Registration<SecurityAlert>(MailKind.Notification, true)]),
            new Hosting("Production"),
            Options.Create(new MailOptions())).StartAsync(TestContext.Current.CancellationToken);
    }

    private static MailTemplateRegistration Registration<T>(MailKind kind, bool isRequired)
        where T : IMailTemplate<T> => new(T.Name, typeof(T), null, kind, isRequired);

    private sealed record Receipt : IMailTemplate<Receipt>
    {
        public static string Name => "app.receipt";

        public static string Description => "Receipt.";

        public MailContent Render(MailContext context) => new("Receipt", "Thanks");
    }

    private sealed record News : IMailTemplate<News>
    {
        public static string Name => "app.news";

        public static string Description => "News.";

        public static MailKind Kind => MailKind.Notification;

        public MailContent Render(MailContext context) => new("News", "News");
    }

    private sealed record SecurityAlert : IMailTemplate<SecurityAlert>
    {
        public static string Name => "app.security-alert";

        public static string Description => "New sign-in.";

        public static MailKind Kind => MailKind.Notification;

        public static bool IsRequired => true;

        public MailContent Render(MailContext context) => new("Alert", "Alert");
    }

    private sealed class NoHandler : IMailUnsubscribeHandler
    {
        public Task UnsubscribeAsync(MailUnsubscription unsubscription, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class Files : IMailAttachmentSource
    {
        public Task<OutgoingAttachment> OpenAsync(
            MailAttachmentRef file,
            Guid? tenantId,
            CancellationToken cancellationToken) =>
            file.FileId == Guid.Empty
                ? throw new MailSendException("An attachment is not clean (Scanning).")
                : Task.FromResult(new OutgoingAttachment("invoice.pdf", "application/pdf", new byte[] { 1, 2, 3 }));
    }

    private sealed class Harness
    {
        private readonly MailDelivery _delivery;

        public Harness(MailUnsubscribeScope scope = MailUnsubscribeScope.ThisType)
        {
            var options = new MailOptions
            {
                AppName = "Test App",
                AppUrl = new Uri("https://app.test"),
                System = new SenderProfile("noreply@app.test"),
                UnsubscribeScope = scope,
            };
            var wrapped = Options.Create(options);
            var clock = new FakeClock(Now);
            Tokens = new MailUnsubscribeTokens(new ReversibleVault(), wrapped);
            _delivery = new MailDelivery(
                new ReversibleVault(),
                new MailTemplates(
                [
                    Registration<Receipt>(MailKind.Transactional, false),
                    Registration<News>(MailKind.Notification, false),
                    Registration<SecurityAlert>(MailKind.Notification, true),
                ]),
                new RecordingRenderer(),
                Transport,
                new MailThrottle(wrapped, clock),
                [],
                wrapped,
                clock,
                new RecordingLogger<MailDelivery>(new LogLines()),
                null,
                new Files(),
                Tokens);
        }

        public RecordingTransport Transport { get; } = new();

        public MailUnsubscribeTokens Tokens { get; }

        public Task<MailDeliveryResult> SendAsync<T>(Guid tenantId)
            where T : IMailTemplate<T>, new() =>
            SendAsync<T>(tenantId, []);

        public Task<MailDeliveryResult> SendAsync<T>(params MailAttachmentRef[] files)
            where T : IMailTemplate<T>, new() =>
            SendAsync<T>(null, files);

        private Task<MailDeliveryResult> SendAsync<T>(Guid? tenantId, MailAttachmentRef[] files)
            where T : IMailTemplate<T>, new() =>
            _delivery.DeliverAsync(
                new ReversibleVault().Protect(JsonSerializer.Serialize(new QueuedMail(
                    T.Name,
                    JsonSerializer.Serialize(new T()),
                    Tim,
                    MailSender.System,
                    Now)
                {
                    Attachments = files,
                    TenantId = tenantId,
                })),
                TestContext.Current.CancellationToken);
    }

    private sealed class Services(
        IMailUnsubscribeHandler? handler
    ) : IServiceProvider,
    IServiceProviderIsService
    {
        public object? GetService(Type serviceType) => serviceType == typeof(IMailTransport)
            ? new RecordingTransport { IsDevCatcher = true }
            : serviceType == typeof(IServiceProviderIsService) ? this : null;

        public bool IsService(Type serviceType) =>
            serviceType == typeof(IMailUnsubscribeHandler) && handler is not null;
    }

    private sealed class Hosting(
        string name
    ) : Microsoft.Extensions.Hosting.IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "app";

        public string ContentRootPath { get; set; } = "/";

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
