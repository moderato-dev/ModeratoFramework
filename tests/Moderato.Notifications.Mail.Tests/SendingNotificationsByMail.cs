using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Mail;
using Moderato.Mail.Abstractions;
using Moderato.Messaging;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Mail.Tests;

public sealed class SendingNotificationsByMail
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    private readonly List<(QueuedMail Mail, Type Type)> _queued = [];
    private readonly Dictionary<string, MailRecipient> _addresses =
        new() { ["u1"] = MailRecipient.User("u1", "u1@example.com") };
    private readonly Preferences _preferences = new();
    private readonly SavedMails _saved;
    private readonly ServiceProvider _provider;

    public SendingNotificationsByMail()
    {
        _saved = new SavedMails(_queued);
        var services = new ServiceCollection();
        services.AddModeratoNotifications();
        services.AddNotificationType<AssignedType>();
        services.AddNotificationType<SecurityType>();
        services.AddNotificationType<OtherType>();
        services.AddNotificationType<WideType>();
        services.AddSingleton<INotificationMailAddresses>(new Addresses(_addresses));
        services.AddKeyedScoped<IMail>("notifications", (_, _) => new QueueingMail(_queued));
        services.AddKeyedSingleton<IOutboxUnitOfWork>("notifications", _saved);
        services.AddSingleton<INotificationUsers, Users>();
        services.AddLogging();
        services.AddSingleton<INotificationPreferenceStore>(_preferences);
        services.AddModeratoNotificationMail(options => options.Module = "notifications");
        _provider = services.BuildServiceProvider();
    }

    private MailChannel Channel => _provider.GetRequiredService<MailChannel>();

    private static NotificationDelivery Delivery(string typeKey, string user = "u1", string title = "Title") =>
        new(Guid.NewGuid(), typeKey, user, NotificationChannels.Mail, "nl", title, "Body", Now)
        {
            Actions = [new NotificationDeliveryAction("approve", "Approve", false)],
        };

    private static MailContext Context(string home = "https://app.example.com/", string? preferences = null) =>
        new(
            new MailApp("App", new Uri("https://app.example.com")), null,
            new MailRecipientContext("U", "en", "UTC"),
            new MailLinks(
                new Uri(home), new Uri("https://app.example.com/in"), new Uri("https://app.example.com/a"),
                preferences is null ? null : new Uri(preferences)),
            Now, new MailSenderContext("system", null, "noreply@example.com"));

    [Fact]
    public async Task An_optional_notification_is_queued_as_a_mail_in_the_language_of_the_user()
    {
        await Channel.SendAsync(Delivery(AssignedType.Key), CancellationToken.None);

        var (mail, type) = Assert.Single(_queued);
        Assert.Equal(typeof(NotificationMail), type);
        Assert.Equal("notifications.notification", mail.Template);
        Assert.Equal("u1@example.com", mail.Recipient.Address);
        Assert.Equal("nl", mail.Language);
    }

    [Fact]
    public async Task A_required_notification_is_queued_as_a_mail_without_unsubscribe()
    {
        await Channel.SendAsync(Delivery(SecurityType.Key), CancellationToken.None);

        var (_, type) = Assert.Single(_queued);
        Assert.Equal(typeof(RequiredNotificationMail), type);
        Assert.True(RequiredNotificationMail.IsRequired);
    }

    [Fact]
    public async Task A_user_without_an_address_gets_no_mail()
    {
        await Channel.SendAsync(Delivery(AssignedType.Key, "nobody"), CancellationToken.None);

        Assert.Empty(_queued);
    }

    [Fact]
    public async Task A_summary_is_one_mail_with_every_notification_oldest_first()
    {
        var older = Delivery(AssignedType.Key, title: "Older") with { CreatedAt = Now.AddHours(-2) };
        var newer = Delivery(SecurityType.Key, title: "Newer");
        var groups = new[] { newer, older }.GroupBy(d => d.TypeKey).ToList();

        await ((INotificationDigestSender)Channel).SendAsync(
            new NotificationDigest("u1", "en", groups), CancellationToken.None);

        var (mail, type) = Assert.Single(_queued);
        Assert.Equal(typeof(NotificationDigestMail), type);
        var model = JsonSerializer.Deserialize<NotificationDigestMail>(mail.Model)!;
        Assert.Equal(["Older", "Newer"], model.Entries.Select(e => e.Title));
        Assert.Equal("notifications.mail.digest-subject (count=2)", model.Subject);
    }

    [Fact]
    public void The_mail_links_the_detail_screen_and_encodes_the_text()
    {
        var id = Guid.NewGuid();

        var content = new NotificationMail(id, "A <b>title</b>", "Body & more", ["Approve"]).Render(Context());

        Assert.Contains($"https://app.example.com/notifications/{id}", content.Text, StringComparison.Ordinal);
        Assert.Contains("- Approve", content.Text, StringComparison.Ordinal);
        Assert.Contains("A &lt;b&gt;title&lt;/b&gt;", content.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>title</b>", content.Html, StringComparison.Ordinal);
    }

    [Fact]
    public void A_body_in_markdown_is_shown_formatted_with_safe_links_in_the_mail_and_the_summary()
    {
        const string body =
            "**Bold** <script>x</script>\n\n- one\n\n[ok](https://a.example) [bad](javascript:alert(1))";
        var id = Guid.NewGuid();

        var mail = new NotificationMail(id, "T", body, []).Render(Context());
        var summary = new NotificationDigestMail("S", [new NotificationDigestEntry(id, "T", body)]).Render(Context());

        foreach (var content in new[] { mail, summary })
        {
            Assert.Contains("<strong>Bold</strong>", content.Html, StringComparison.Ordinal);
            Assert.Contains("<li>one</li>", content.Html, StringComparison.Ordinal);
            Assert.Contains("href=\"https://a.example\"", content.Html, StringComparison.Ordinal);
            Assert.DoesNotContain("javascript:", content.Html, StringComparison.Ordinal);
            Assert.DoesNotContain("<script>", content.Html, StringComparison.Ordinal);
            Assert.DoesNotContain("**", content.Text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_registration_resolves_the_channel_the_summary_sender_and_the_unsubscribe_handler()
    {
        using var scope = _provider.CreateScope();

        Assert.Single(scope.ServiceProvider.GetServices<INotificationChannel>(), c => c is MailChannel);
        Assert.IsType<MailChannel>(scope.ServiceProvider.GetRequiredService<INotificationDigestSender>());
        Assert.IsType<NotificationMailUnsubscribe>(scope.ServiceProvider.GetRequiredService<IMailUnsubscribeHandler>());
    }

    [Fact]
    public async Task A_mail_of_a_type_names_that_type_for_its_unsubscribe()
    {
        await Channel.SendAsync(Delivery(AssignedType.Key), CancellationToken.None);

        Assert.Equal(AssignedType.Key, Assert.Single(_queued).Mail.Topic);
    }

    private Task Unsubscribe(string? topic, MailUnsubscribeScope scope) =>
        _provider.GetRequiredService<IMailUnsubscribeHandler>().UnsubscribeAsync(
            new MailUnsubscription(MailRecipient.User("u1", "u1@example.com"), NotificationMail.Name, scope)
            {
                Topic = topic,
            },
            CancellationToken.None);

    [Fact]
    public async Task One_click_unsubscribe_of_this_type_switches_off_only_that_type()
    {
        await Unsubscribe(AssignedType.Key, MailUnsubscribeScope.ThisType);

        Assert.Equal([AssignedType.Key], _preferences.Saved.Select(p => p.TypeKey));
        Assert.Equal(NotificationFrequency.Off, _preferences.Saved[0].MailFrequency);
    }

    [Fact]
    public async Task One_click_unsubscribe_of_all_optional_leaves_required_types_on()
    {
        await Unsubscribe(AssignedType.Key, MailUnsubscribeScope.AllOptional);

        Assert.Equal(
            [AssignedType.Key, OtherType.Key, WideType.Key], _preferences.Saved.Select(p => p.TypeKey).Order());
    }

    [Fact]
    public async Task A_type_that_says_all_optional_switches_off_all_optional_on_a_this_type_scope()
    {
        await Unsubscribe(WideType.Key, MailUnsubscribeScope.ThisType);

        Assert.Equal(
            [AssignedType.Key, OtherType.Key, WideType.Key], _preferences.Saved.Select(p => p.TypeKey).Order());
    }

    [Fact]
    public async Task A_summary_mail_names_no_type_and_switches_off_all_optional_types()
    {
        await Unsubscribe(null, MailUnsubscribeScope.ThisType);

        Assert.Equal(
            [AssignedType.Key, OtherType.Key, WideType.Key], _preferences.Saved.Select(p => p.TypeKey).Order());
    }

    [Fact]
    public async Task A_summary_is_queued_in_the_tenant_of_its_digest_not_the_ambient_one()
    {
        var (one, two) = (Guid.NewGuid(), Guid.NewGuid());
        foreach (var tenant in new[] { one, two })
        {
            var groups = new[] { Delivery(AssignedType.Key) with { TenantId = tenant } }
                .GroupBy(d => d.TypeKey).ToList();
            await ((INotificationDigestSender)Channel).SendAsync(
                new NotificationDigest("u1", "en", groups) { TenantId = tenant }, CancellationToken.None);
        }

        Assert.Equal([one, two], _queued.Select(q => q.Mail.TenantId));
    }

    [Fact]
    public async Task A_dispatched_notification_saves_its_mail()
    {
        var notification = Queued(new AssignedType());

        await _provider.GetRequiredService<NotificationDispatcher>()
            .DispatchAsync(notification, CancellationToken.None);

        Assert.Equal(1, _saved.Count);
    }

    [Fact]
    public async Task A_summary_mail_is_saved_before_its_items_are_removed()
    {
        var groups = new[] { Delivery(AssignedType.Key) }.GroupBy(d => d.TypeKey).ToList();

        await ((INotificationDigestSender)Channel).SendAsync(
            new NotificationDigest("u1", "en", groups), CancellationToken.None);

        Assert.Equal(1, _saved.Count);
    }

    [Fact]
    public void The_mails_link_the_detail_screen_on_the_address_of_the_tenant()
    {
        var id = Guid.NewGuid();
        var context = Context(home: "https://app.example.com/t/acme/");

        var mail = new NotificationMail(id, "T", "B", []).Render(context);
        var summary = new NotificationDigestMail("S", [new NotificationDigestEntry(id, "T", "B")]).Render(context);

        Assert.Contains($"https://app.example.com/t/acme/notifications/{id}", mail.Text, StringComparison.Ordinal);
        Assert.Contains($"https://app.example.com/t/acme/notifications/{id}", summary.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_mails_link_the_preferences_only_when_the_app_has_that_page()
    {
        const string page = "https://app.example.com/account/notifications";
        IMailTemplate[] mails =
        [
            new NotificationMail(Guid.NewGuid(), "T", "B", []) { PreferencesTitle = "Preferences" },
            new RequiredNotificationMail(Guid.NewGuid(), "T", "B", []) { PreferencesTitle = "Preferences" },
            new NotificationDigestMail("S", [new NotificationDigestEntry(Guid.NewGuid(), "T", "B")])
            {
                PreferencesTitle = "Preferences",
            },
        ];

        foreach (var mail in mails)
        {
            var with = mail.Render(Context(preferences: page));
            Assert.Contains($"Preferences: {page}", with.Text, StringComparison.Ordinal);
            Assert.Contains($"<a href=\"{page}\">Preferences</a>", with.Html, StringComparison.Ordinal);
            Assert.DoesNotContain("Preferences", mail.Render(Context()).Html, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(null, "is not set")]
    [InlineData("tickets", "UseMail")]
    [InlineData("unsaved", nameof(IOutboxUnitOfWork))]
    public void A_module_whose_mails_would_never_leave_stops_the_start(string? module, string expected)
    {
        var services = new ServiceCollection();
        services.AddKeyedScoped<IMail>("unsaved", (_, _) => new QueueingMail(_queued));
        services.AddModeratoNotificationMail(options => options.Module = module);
        using var provider = services.BuildServiceProvider();

        var error = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<NotificationMailOptions>>().Value);

        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    private static QueuedNotification Queued<T>(T model)
        where T : class, INotificationType<T>
    {
        var stager = new Stager();
        new NotificationBuilder(stager, new FixedTime(), null, "u1").Send(model).Queue();
        return stager.Staged!;
    }

    private sealed class Stager : INotificationStager
    {
        public QueuedNotification? Staged { get; private set; }

        public void Stage(QueuedNotification notification) => Staged = notification;
    }

    private sealed class Users : INotificationUsers
    {
        public Task<NotificationUser?> FindAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult<NotificationUser?>(new("nl", "Europe/Brussels"));
    }

    // How many queued mails a save has stored.
    private sealed class SavedMails(
        List<(QueuedMail Mail, Type Type)> queued
    ) : IOutboxUnitOfWork
    {
        public int Count { get; private set; }

        public Task SaveAsync(CancellationToken cancellationToken)
        {
            Count = queued.Count;
            return Task.CompletedTask;
        }
    }

    private sealed record AssignedType : INotificationType<AssignedType>
    {
        public static string Key => "tickets.assigned";
        public static string Description => "d";
        public static string RecipientRule => "r";
        public static IReadOnlyList<string> Channels => [NotificationChannels.Inbox, NotificationChannels.Mail];
        public NotificationText Title => NotificationText.Of("t");
        public NotificationText Body => NotificationText.Of("b");
    }

    private sealed record OtherType : INotificationType<OtherType>
    {
        public static string Key => "tickets.commented";
        public static string Description => "d";
        public static string RecipientRule => "r";
        public static IReadOnlyList<string> Channels => [NotificationChannels.Inbox, NotificationChannels.Mail];
        public NotificationText Title => NotificationText.Of("t");
        public NotificationText Body => NotificationText.Of("b");
    }

    private sealed record WideType : INotificationType<WideType>
    {
        public static string Key => "tickets.wide";
        public static string Description => "d";
        public static string RecipientRule => "r";
        public static IReadOnlyList<string> Channels => [NotificationChannels.Inbox, NotificationChannels.Mail];
        public static NotificationUnsubscribeScope Unsubscribe => NotificationUnsubscribeScope.AllOptional;
        public NotificationText Title => NotificationText.Of("t");
        public NotificationText Body => NotificationText.Of("b");
    }

    private sealed record SecurityType : INotificationType<SecurityType>
    {
        public static string Key => "identity.security";
        public static string Description => "d";
        public static string RecipientRule => "r";
        public static IReadOnlyList<string> Channels => [NotificationChannels.Inbox, NotificationChannels.Mail];
        public static bool IsRequired => true;
        public NotificationText Title => NotificationText.Of("t");
        public NotificationText Body => NotificationText.Of("b");
    }

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Preferences : INotificationPreferenceStore
    {
        public List<NotificationPreference> Saved { get; } = [];

        public Task<NotificationPreference?> GetAsync(
            string userId, Guid? tenantId, string typeKey, CancellationToken cancellationToken) =>
            Task.FromResult<NotificationPreference?>(null);

        public Task SaveAsync(
            string userId, Guid? tenantId, NotificationPreference preference, CancellationToken cancellationToken)
        {
            Saved.Add(preference);
            return Task.CompletedTask;
        }
    }

    private sealed class Addresses(
        Dictionary<string, MailRecipient> known
    ) : INotificationMailAddresses
    {
        public Task<MailRecipient?> FindAsync(string userId, Guid? tenantId, CancellationToken cancellationToken) =>
            Task.FromResult(known.GetValueOrDefault(userId));
    }

    private sealed class QueueingMail(
        List<(QueuedMail Mail, Type Type)> queued
    ) : IMail,
        IMailStager
    {
        public MailBuilder To(MailRecipient recipient) => new(this, new FixedTime(), null, recipient);

        public void Stage(QueuedMail mail, MailKind kind, Type templateType) => queued.Add((mail, templateType));
    }
}
