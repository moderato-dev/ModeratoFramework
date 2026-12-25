using System.Text.Json;
using Microsoft.Extensions.Options;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications;

/// <summary>Signs and checks links with a lifetime; the app connects Data Protection or its own signer.</summary>
public interface INotificationLinkSigner
{
    /// <summary>Signs a payload for one purpose.</summary>
    /// <param name="purpose">What the token is for.</param>
    /// <param name="payload">The text inside.</param>
    /// <param name="lifetime">How long it works.</param>
    /// <returns>The token.</returns>
    string Sign(string purpose, string payload, TimeSpan lifetime);

    /// <summary>Checks a token.</summary>
    /// <param name="purpose">What the token is for.</param>
    /// <param name="token">The token.</param>
    /// <returns>The payload, or <see langword="null"/> when wrong or expired.</returns>
    string? Verify(string purpose, string token);
}

/// <summary>Settings of notifications, section <c>Moderato:Notifications</c>.</summary>
public sealed class NotificationOptions
{
    /// <summary>The section name.</summary>
    public const string SectionName = "Moderato:Notifications";

    /// <summary>How long a direct action link works.</summary>
    public TimeSpan DirectActionLifetime { get; set; } = TimeSpan.FromDays(7);
}

/// <summary>What a direct action link allows: one user, one action on one notification.</summary>
/// <param name="UserId">The user.</param>
/// <param name="NotificationId">The notification.</param>
/// <param name="TypeKey">The type.</param>
/// <param name="ActionKey">The action.</param>
public sealed record NotificationActionClaim(
    string UserId,
    Guid NotificationId,
    string TypeKey,
    string ActionKey
);

/// <summary>The links in mails and pushes: the one-click unsubscribe (RFC 8058) and direct actions.</summary>
public sealed class NotificationLinks(
    NotificationTypes types,
    INotificationPolicy policy,
    INotificationPreferenceStore preferences,
    INotificationLinkSigner signer,
    IOptions<NotificationOptions> options
)
{
    private const string UnsubscribePurpose = "unsubscribe";
    private const string ActionPurpose = "action";

    /// <summary>The unsubscribe token of a mail (POSTed without page or sign-in); null for a required type.</summary>
    /// <param name="typeKey">The type of the mail.</param>
    /// <param name="userId">The recipient.</param>
    /// <param name="tenantId">The tenant: read for the policy and kept in the token, so the click switches off the
    /// choice of that tenant.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    public async Task<string?> UnsubscribeTokenAsync(
        string typeKey, string userId, Guid? tenantId, CancellationToken cancellationToken)
    {
        var type = Find(typeKey);
        var limits = await policy.GetAsync(typeKey, tenantId, cancellationToken);
        return limits.IsRequired ?? type.IsRequired
            ? null
            : signer.Sign(UnsubscribePurpose, Pack(userId, tenantId?.ToString(), typeKey), TimeSpan.FromDays(3650));
    }

    /// <summary>Handles the one-click POST: switches off what the type says (this type or all optional).</summary>
    /// <param name="token">The token of the mail.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns><see langword="false"/> when the token is not valid.</returns>
    public async Task<bool> UnsubscribeAsync(string token, CancellationToken cancellationToken)
    {
        var payload = signer.Verify(UnsubscribePurpose, token);
        if (Unpack(payload) is not [string userId, var tenant, string typeKey]
            || types.Find(typeKey) is not { } type
            || !TryTenant(tenant, out var tenantId))
        {
            return false;
        }

        var targets = type.Unsubscribe == NotificationUnsubscribeScope.ThisType
            ? [type]
            : types.All.Where(t => !t.IsRequired && t.Channels.Contains(NotificationChannels.Mail)).ToList();
        foreach (var target in targets)
        {
            var current = await preferences.GetAsync(userId, tenantId, target.Key, cancellationToken);
            await preferences.SaveAsync(
                userId,
                tenantId,
                new NotificationPreference(
                    target.Key, current?.Channels ?? new Dictionary<string, bool>(), NotificationFrequency.Off),
                cancellationToken);
        }

        return true;
    }

    /// <summary>The token of a direct action link.</summary>
    /// <param name="claim">User, notification and action.</param>
    /// <returns>The token, or <see langword="null"/> when the action is not allowed to run directly.</returns>
    public string? ActionToken(NotificationActionClaim claim)
    {
        ArgumentNullException.ThrowIfNull(claim);
        var action = Find(claim.TypeKey).Actions.FirstOrDefault(a => a.Key == claim.ActionKey);
        return action is { CanRunDirectly: true }
            ? signer.Sign(
                ActionPurpose,
                Pack(claim.UserId, claim.NotificationId.ToString(), claim.TypeKey, claim.ActionKey),
                options.Value.DirectActionLifetime)
            : null;
    }

    /// <summary>Reads a direct action token. The caller still checks the permission of the user at the click.</summary>
    /// <param name="token">The token.</param>
    /// <returns>The claim, or <see langword="null"/> when wrong or expired.</returns>
    public NotificationActionClaim? ReadAction(string token)
    {
        var parts = Unpack(signer.Verify(ActionPurpose, token));
        return parts is [string user, string id, string type, string action]
            && Guid.TryParse(id, out var notificationId)
            ? new NotificationActionClaim(user, notificationId, type, action)
            : null;
    }

    // JSON array: a user ID is a free string and may hold any separator.
    private static string Pack(params string?[] parts) => JsonSerializer.Serialize(parts);

    private static string?[]? Unpack(string? payload)
    {
        try
        {
            return payload is null ? null : JsonSerializer.Deserialize<string?[]>(payload);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool TryTenant(string? text, out Guid? tenantId)
    {
        tenantId = null;
        if (text is null)
            return true;

        var valid = Guid.TryParse(text, out var parsed);
        tenantId = valid ? parsed : null;
        return valid;
    }

    private NotificationTypeDefinition Find(string key) =>
        types.Find(key) ?? throw new InvalidOperationException($"Notification type '{key}' is not registered.");
}
