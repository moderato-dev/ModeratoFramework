using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Moderato.Notifications.Abstractions;

/// <summary>A notification waiting to be dispatched: stored with the business change (outbox).</summary>
/// <param name="Id">The ID of the notification; its own URL.</param>
/// <param name="TypeKey">The key of the notification type.</param>
/// <param name="Model">The model of the type, as JSON.</param>
/// <param name="UserId">The recipient, a user of the app.</param>
/// <param name="CreatedAt">When it was queued.</param>
public sealed record QueuedNotification(
    Guid Id,
    string TypeKey,
    string Model,
    string UserId,
    DateTimeOffset CreatedAt
)
{
    /// <summary>The tenant it was queued in.</summary>
    public Guid? TenantId { get; init; }

    /// <summary>The item it is about.</summary>
    public NotificationEntityLink? About { get; init; }

    /// <summary>The language the builder forces.</summary>
    public string? Language { get; init; }
}

/// <summary>Queues notifications in the unit of work of one module; resolve it keyed by module name.</summary>
[SuppressMessage("Naming", "CA1716", Justification = "To reads as the sentence; the framework targets C# only.")]
public interface INotifications
{
    /// <summary>Starts a notification to a user of the app.</summary>
    /// <param name="userId">The ID of the user; someone outside the app gets mail directly.</param>
    /// <returns>The builder.</returns>
    NotificationBuilder To(string userId);
}

/// <summary>Stages a <see cref="QueuedNotification"/>; implemented by
/// <c>Moderato.Notifications.Messaging</c>.</summary>
public interface INotificationStager
{
    /// <summary>Stages the notification in the caller's unit of work.</summary>
    /// <param name="notification">The notification.</param>
    void Stage(QueuedNotification notification);
}

/// <summary>The fluent builder: <c>notifications.To(id).Send(new TicketAssigned(t)).About("ticket", tid).Queue()</c>.
/// </summary>
public sealed class NotificationBuilder
{
    private readonly INotificationStager _stager;
    private readonly TimeProvider _time;
    private readonly Guid? _tenantId;
    private readonly string _userId;
    private QueuedNotification? _notification;

    /// <summary>Creates the builder; use <see cref="INotifications.To"/>.</summary>
    /// <param name="stager">Where the notification goes.</param>
    /// <param name="time">The clock.</param>
    /// <param name="tenantId">The tenant of the current scope.</param>
    /// <param name="userId">The recipient.</param>
    public NotificationBuilder(INotificationStager stager, TimeProvider time, Guid? tenantId, string userId)
    {
        ArgumentNullException.ThrowIfNull(stager);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        _stager = stager;
        _time = time;
        _tenantId = tenantId;
        _userId = userId;
    }

    /// <summary>The notification type and its data.</summary>
    /// <typeparam name="TType">The notification type, a record.</typeparam>
    /// <param name="model">The data of this notification.</param>
    /// <returns>This builder.</returns>
    public NotificationBuilder Send<TType>(TType model)
        where TType : class, INotificationType<TType>
    {
        ArgumentNullException.ThrowIfNull(model);
        _notification = new QueuedNotification(
            Guid.CreateVersion7(), TType.Key, JsonSerializer.Serialize(model), _userId, _time.GetUtcNow())
        {
            TenantId = _tenantId,
            About = ((INotificationType)model).About,
        };
        return this;
    }

    /// <summary>Links the notification to an item, over the link of the type.</summary>
    /// <param name="entityType">The kind of entity.</param>
    /// <param name="entityId">The ID.</param>
    /// <returns>This builder.</returns>
    public NotificationBuilder About(string entityType, string entityId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);
        ArgumentException.ThrowIfNullOrWhiteSpace(entityId);
        _notification = Current() with { About = new NotificationEntityLink(entityType, entityId) };
        return this;
    }

    /// <summary>Forces the language, over that of the recipient.</summary>
    /// <param name="language">The language, such as <c>nl</c>.</param>
    /// <returns>This builder.</returns>
    public NotificationBuilder InLanguage(string language)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        _notification = Current() with { Language = language };
        return this;
    }

    /// <summary>Stages the notification; it is dispatched after the commit.</summary>
    /// <exception cref="InvalidOperationException">No <see cref="Send{TType}"/> yet.</exception>
    public void Queue() => _stager.Stage(Current());

    private QueuedNotification Current() =>
        _notification ?? throw new InvalidOperationException(
            "A notification needs a type: call Send(...) first.");
}
