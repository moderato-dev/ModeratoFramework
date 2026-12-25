namespace Moderato.Notifications.Abstractions;

/// <summary>A message as translation key and parameters; it is translated in the language of each recipient.</summary>
/// <param name="Key">The translation key.</param>
/// <param name="Parameters">The values for the placeholders of the translation.</param>
public sealed record NotificationText(string Key, IReadOnlyDictionary<string, string> Parameters)
{
    /// <summary>A text with parameters.</summary>
    /// <param name="key">The translation key.</param>
    /// <param name="parameters">Name and value pairs.</param>
    /// <returns>The text.</returns>
    public static NotificationText Of(string key, params (string Name, string Value)[] parameters)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return new(key, parameters.ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal));
    }
}

/// <summary>The title and body of a notification, in one channel.</summary>
/// <param name="Title">The title.</param>
/// <param name="Body">The body.</param>
public sealed record NotificationMessage(NotificationText Title, NotificationText Body);

/// <summary>The item a notification is about; its detail screen opens from the notification.</summary>
/// <param name="EntityType">The kind of entity, such as <c>ticket</c>.</param>
/// <param name="EntityId">The ID of the entity.</param>
public sealed record NotificationEntityLink(string EntityType, string EntityId);

/// <summary>An action of a notification type, such as Approve. It is defined on the type, never per send.</summary>
/// <param name="Key">The key, unique within the type.</param>
/// <param name="TitleKey">The translation key of the button text.</param>
/// <param name="CanRunDirectly">A harmless action (Mark as read) the client app lets run from a mail or push without
/// opening the app first.</param>
public sealed record NotificationAction(string Key, string TitleKey, bool CanRunDirectly = false);
