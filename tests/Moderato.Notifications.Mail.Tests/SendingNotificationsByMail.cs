using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Mail;
using Moderato.Mail.Abstractions;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Mail.Tests;

public sealed class SendingNotificationsByMail
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    private readonly List<(QueuedMail Mail, Type Type)> _queued = [];
    private readonly Dictionary<string, MailRecipient> _addresses =
        new() { ["u1"] = MailRecipient.User("u1", "u1@example.com") };
    private readonly Preferences _preferences = new();
    private readonly ServiceProvider _provider;

    public SendingNotificationsByMail()
    {
        var services = new ServiceCollection();
        services.AddModeratoNotifications();
        services.AddNotificationType<AssignedType>();
        services.AddNotificationType<SecurityType>();
        services.AddNotificationType<OtherType>();
        services.AddNotificationType<WideType>();
        services.AddSingleton<INotificationMailAddresses>(new Addresses(_addresses));
        services.AddKeyedScoped<IMail>("notifications", (_, _) => new QueueingMail(_queued));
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

    private static MailContext Context() =>
        new(
            new MailApp("App", new Uri("https://app.example.com")), null,
            new MailRecipientContext("U", "en", "UTC"),
            new MailLinks(
                new Uri("https://app.example.com/in"), new Uri("https://app.example.com/a"),
                new Uri("https://app.example.com/n")),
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
    public void Without_a_module_the_app_does_not_start()
    {
        var result = new NotificationMailOptionsValidator().Validate(null, new NotificationMailOptions());

        Assert.True(result.Failed);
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
