using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Tests;

internal sealed record TicketAssigned(string Ticket, string Id) : INotificationType<TicketAssigned>
{
    public static string Key => "tickets.assigned";

    public static string Description => "A ticket is assigned to you.";

    public static string RecipientRule => "the assignee";

    public static IReadOnlyList<string> Channels => [NotificationChannels.Inbox, NotificationChannels.Mail];

    public static IReadOnlyList<string> DefaultChannels => [NotificationChannels.Inbox, NotificationChannels.Mail];

    public static IReadOnlyList<NotificationFrequency> MailChoices =>
        [NotificationFrequency.Now, NotificationFrequency.Daily, NotificationFrequency.Weekly];

    public static IReadOnlyList<NotificationAction> Actions =>
        [new("open", "tickets.open"), new("read", "tickets.mark-read", CanRunDirectly: true)];

    public NotificationText Title => NotificationText.Of("tickets.assigned.title", ("ticket", Ticket));

    public NotificationText Body => NotificationText.Of("tickets.assigned.body", ("ticket", Ticket));

    NotificationEntityLink? INotificationType.About => new("ticket", Id);
}

internal sealed record PasswordChanged : INotificationType<PasswordChanged>
{
    public static string Key => "identity.password-changed";

    public static string Description => "Your password was changed.";

    public static string RecipientRule => "the user";

    public static IReadOnlyList<string> Channels => [NotificationChannels.Inbox, NotificationChannels.Mail];

    public static bool IsRequired => true;

    public NotificationText Title => NotificationText.Of("identity.password-changed.title");

    public NotificationText Body => NotificationText.Of("identity.password-changed.body");
}

internal sealed record BadKey : INotificationType<BadKey>
{
    public static string Key => "Bad Key";

    public static string Description => "-";

    public static string RecipientRule => "-";

    public NotificationText Title => NotificationText.Of("t");

    public NotificationText Body => NotificationText.Of("b");
}

internal sealed record PushWithoutLockScreen : INotificationType<PushWithoutLockScreen>
{
    public static string Key => "tickets.pushed";

    public static string Description => "-";

    public static string RecipientRule => "-";

    public static IReadOnlyList<string> Channels => [NotificationChannels.Push];

    public NotificationText Title => NotificationText.Of("t");

    public NotificationText Body => NotificationText.Of("b");
}

internal sealed class FakePolicy : INotificationPolicy
{
    public NotificationTypePolicy Policy { get; set; } = NotificationTypePolicy.None;

    public Task<NotificationTypePolicy> GetAsync(string typeKey, Guid? tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(Policy);
}

internal sealed class FakePreferences : INotificationPreferenceStore
{
    public Dictionary<(string User, Guid? Tenant, string Type), NotificationPreference> Saved { get; } = [];

    public void Choose(string typeKey, NotificationFrequency? frequency, params (string Channel, bool On)[] channels) =>
        ChooseIn(null, typeKey, frequency, channels);

    public void ChooseIn(
        Guid? tenantId,
        string typeKey,
        NotificationFrequency? frequency,
        params (string Channel, bool On)[] channels) =>
        Saved[("u1", tenantId, typeKey)] = new(typeKey, channels.ToDictionary(c => c.Channel, c => c.On), frequency);

    public Task<NotificationPreference?> GetAsync(
        string userId, Guid? tenantId, string typeKey, CancellationToken cancellationToken) =>
        Task.FromResult(Saved.GetValueOrDefault((userId, tenantId, typeKey)));

    public Task SaveAsync(
        string userId, Guid? tenantId, NotificationPreference preference, CancellationToken cancellationToken)
    {
        Saved[(userId, tenantId, preference.TypeKey)] = preference;
        return Task.CompletedTask;
    }
}

internal sealed class FakeUsers : INotificationUsers
{
    public Dictionary<string, NotificationUser> Known { get; } =
        new() { ["u1"] = new("nl", "Europe/Brussels") };

    public Task<NotificationUser?> FindAsync(string userId, CancellationToken cancellationToken) =>
        Task.FromResult(Known.GetValueOrDefault(userId));
}

internal sealed class DutchTranslator : INotificationTranslator
{
    public string Translate(NotificationText text, string language) =>
        $"{language}:{text.Key}:{string.Join(",", text.Parameters.Select(p => p.Value))}";
}

internal sealed class RecordingChannel(
    string key
) : INotificationChannel
{
    public string Key => key;

    public string NameKey => $"channels.{key}";

    public List<NotificationDelivery> Sent { get; } = [];

    public Task SendAsync(NotificationDelivery delivery, CancellationToken cancellationToken)
    {
        Sent.Add(delivery);
        return Task.CompletedTask;
    }
}

internal sealed class FakeDigestStore : INotificationDigestStore
{
    public List<DigestItem> Items { get; } = [];

    public HashSet<Guid> Read { get; } = [];

    public Task AddAsync(DigestItem item, CancellationToken cancellationToken)
    {
        Items.Add(item);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<DigestItem>> PendingAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<DigestItem>>(Items.ToList());

    public Task<bool> IsReadAsync(Guid notificationId, CancellationToken cancellationToken) =>
        Task.FromResult(Read.Contains(notificationId));

    public Task RemoveAsync(IReadOnlyCollection<Guid> notificationIds, CancellationToken cancellationToken)
    {
        Items.RemoveAll(i => notificationIds.Contains(i.Delivery.Id));
        return Task.CompletedTask;
    }
}

internal sealed class RecordingDigestSender : INotificationDigestSender
{
    public List<NotificationDigest> Sent { get; } = [];

    public string? FailFor { get; set; }

    public bool HasTimeout { get; set; }

    public Task SendAsync(NotificationDigest digest, CancellationToken cancellationToken)
    {
        if (digest.UserId == FailFor)
            throw HasTimeout
                ? new TaskCanceledException("http timeout")
                : new InvalidOperationException("mail server down");

        Sent.Add(digest);
        return Task.CompletedTask;
    }
}

internal sealed class PlainSigner : INotificationLinkSigner
{
    public string Sign(string purpose, string payload, TimeSpan lifetime) => $"{purpose}~{payload}";

    public string? Verify(string purpose, string token) =>
        token.StartsWith(purpose + "~", StringComparison.Ordinal) ? token[(purpose.Length + 1)..] : null;
}

internal sealed class RecordingStager : INotificationStager
{
    public List<QueuedNotification> Staged { get; } = [];

    public void Stage(QueuedNotification notification) => Staged.Add(notification);
}

internal sealed class Harness
{
    public static readonly DateTimeOffset Now = new(2026, 12, 25, 7, 0, 0, TimeSpan.Zero);

    public Harness(params Func<NotificationTypeDefinition>[] definitions)
    {
        Types = new NotificationTypes(
            (definitions.Length == 0
                ? [NotificationTypeDefinition.Of<TicketAssigned>, NotificationTypeDefinition.Of<PasswordChanged>]
                : definitions).Select(d => d()));
        Router = new NotificationRouter(Policy, Preferences);
        Dispatcher = new NotificationDispatcher(
            Types, Router, Users, new DutchTranslator(), [Inbox, Mail],
            NullLogger<NotificationDispatcher>.Instance, Digests, TextSource);
        Links = new NotificationLinks(
            Types, Policy, Preferences, new PlainSigner(), Options.Create(new NotificationOptions()));
    }

    public FakeTextSource TextSource { get; } = new();

    public FakePolicy Policy { get; } = new();

    public FakePreferences Preferences { get; } = new();

    public FakeUsers Users { get; } = new();

    public FakeDigestStore Digests { get; } = new();

    public RecordingChannel Inbox { get; } = new(NotificationChannels.Inbox);

    public RecordingChannel Mail { get; } = new(NotificationChannels.Mail);

    public NotificationTypes Types { get; }

    public NotificationRouter Router { get; }

    public NotificationDispatcher Dispatcher { get; }

    public NotificationLinks Links { get; }

    public static QueuedNotification Queued<T>(T model, string user = "u1", Guid? tenantId = null)
        where T : class, INotificationType<T>
    {
        var stager = new RecordingStager();
        new NotificationBuilder(stager, new FixedTime(Now), tenantId, user).Send(model).Queue();
        return stager.Staged.Single();
    }

    public NotificationTypeDefinition Type(string key) => Types.Find(key)!;
}

internal sealed class FixedTime(
    DateTimeOffset now
) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

internal sealed class FakeTextSource : INotificationTextSource
{
    public Dictionary<(string Type, string Channel, string Language), NotificationTextOverride> Texts { get; } = [];

    public Task<NotificationTextOverride?> FindAsync(
        string typeKey, string channel, string language, Guid? tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(Texts.GetValueOrDefault((typeKey, channel, language)));
}
