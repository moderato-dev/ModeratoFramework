using System.Text.Json;
using System.Text.RegularExpressions;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications;

/// <summary>What a notification type declares, read once from its static members.</summary>
public sealed record NotificationTypeDefinition(
    string Key,
    Type Type,
    string Description,
    string RecipientRule,
    IReadOnlyList<string> Channels,
    IReadOnlyList<string> DefaultChannels,
    bool IsRequired,
    IReadOnlyList<NotificationAction> Actions,
    IReadOnlyList<NotificationFrequency> MailChoices,
    NotificationFrequency DefaultMailFrequency,
    NotificationUnsubscribeScope Unsubscribe,
    NotificationLockScreen? LockScreen
)
{
    internal static NotificationTypeDefinition Of<TType>()
        where TType : class, INotificationType<TType> =>
        new(
            TType.Key, typeof(TType), TType.Description, TType.RecipientRule, TType.Channels, TType.DefaultChannels,
            TType.IsRequired, TType.Actions, TType.MailChoices, TType.DefaultMailFrequency, TType.Unsubscribe,
            TType.LockScreen);
}

/// <summary>The notification types of the app by key; filled by <c>services.AddNotificationType&lt;T&gt;()</c>.
/// Wrong declarations fail at start.</summary>
public sealed partial class NotificationTypes
{
    private readonly Dictionary<string, NotificationTypeDefinition> _byKey;

    internal NotificationTypes(IEnumerable<NotificationTypeDefinition> definitions)
    {
        _byKey = [];
        foreach (var definition in definitions)
        {
            Validate(definition);
            if (!_byKey.TryAdd(definition.Key, definition))
                throw new InvalidOperationException($"Notification type '{definition.Key}' is registered twice.");
        }
    }

    /// <summary>All types.</summary>
    public IReadOnlyCollection<NotificationTypeDefinition> All => _byKey.Values;

    /// <summary>Finds a type.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The type, or <see langword="null"/>.</returns>
    public NotificationTypeDefinition? Find(string key) => _byKey.GetValueOrDefault(key);

    internal INotificationType Read(QueuedNotification notification)
    {
        var definition = Find(notification.TypeKey)
            ?? throw new InvalidOperationException($"Notification type '{notification.TypeKey}' is not registered.");
        return (INotificationType?)JsonSerializer.Deserialize(notification.Model, definition.Type)
            ?? throw new InvalidOperationException($"The model of '{notification.TypeKey}' is empty.");
    }

    private static void Validate(NotificationTypeDefinition t)
    {
        if (!KeyPattern().IsMatch(t.Key))
            throw new InvalidOperationException(
                $"Notification type key '{t.Key}' must be <module>.<kebab-name> (identity.password-changed).");

        if (t.Channels.Count == 0)
            throw new InvalidOperationException($"Notification type '{t.Key}' needs at least one channel.");

        if (t.DefaultChannels.Except(t.Channels).Any())
            throw new InvalidOperationException($"Notification type '{t.Key}': a default channel is not in Channels.");

        if (t.IsRequired && t.DefaultChannels.Count == 0)
            throw new InvalidOperationException($"Notification type '{t.Key}' is required: add a default channel.");

        if (t.Channels.Contains(NotificationChannels.Push) && t.LockScreen is null)
            throw new InvalidOperationException(
                $"Notification type '{t.Key}' uses push: say whether the lock screen shows Details or a Neutral text.");

        if (t.MailChoices.Count == 0 || !t.MailChoices.Contains(t.DefaultMailFrequency))
            throw new InvalidOperationException($"Notification type '{t.Key}': default mail choice is not offered.");

        if (t.Actions.GroupBy(a => a.Key).Any(g => g.Count() > 1))
            throw new InvalidOperationException($"Notification type '{t.Key}' has two actions with the same key.");
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*\\.[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex KeyPattern();
}
