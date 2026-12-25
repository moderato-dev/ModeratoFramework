using System.Text.Json;
using Microsoft.Extensions.Options;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail;

/// <summary>What one click on the unsubscribe button of a mail program switches off; the client app chooses.</summary>
public enum MailUnsubscribeScope
{
    /// <summary>This mail type, by mail.</summary>
    ThisType,

    /// <summary>All optional notification mails.</summary>
    AllOptional,
}

/// <summary>An unsubscribe request read from a mail's one-click link.</summary>
/// <param name="Recipient">Who unsubscribes.</param>
/// <param name="Template">The name of the mail type of the mail that was clicked.</param>
/// <param name="Scope">What to switch off.</param>
/// <param name="TenantId">The tenant the mail was sent in, or <see langword="null"/> for the host scope: the link is
/// anonymous on the shared app address, so this tells the handler whose preferences to change.</param>
public sealed record MailUnsubscription(
    MailRecipient Recipient,
    string Template,
    MailUnsubscribeScope Scope,
    Guid? TenantId = null
)
{
    /// <summary>What the mail named for its unsubscribe, such as a notification type key; <see langword="null"/> when
    /// the mail names nothing.</summary>
    public string? Topic { get; init; }
}

/// <summary>Switches off mail for a recipient; implemented by the notification preferences of the app or module. The
/// endpoint of <c>MapMailUnsubscribe</c> calls it: no sign-in, so it only does what the token allows.</summary>
public interface IMailUnsubscribeHandler
{
    /// <summary>Switches the mail off.</summary>
    /// <param name="unsubscription">The request.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>A task that completes when it is saved.</returns>
    Task UnsubscribeAsync(MailUnsubscription unsubscription, CancellationToken cancellationToken);
}

/// <summary>Creates and reads the one-click unsubscribe links. A link holds the recipient and mail type, encrypted
/// like a waiting mail, so it cannot be changed or made for another recipient.</summary>
public sealed class MailUnsubscribeTokens(
    IMailVault vault,
    IOptions<MailOptions> options
)
{
    private sealed record Payload(
        MailRecipient Recipient,
        string Template,
        MailUnsubscribeScope Scope,
        Guid? TenantId,
        string? Topic = null
    );

    /// <summary>The one-click address of a mail.</summary>
    /// <param name="recipient">The recipient of the mail.</param>
    /// <param name="template">The name of the mail type.</param>
    /// <param name="tenantId">The tenant of the mail, or <see langword="null"/> for the host scope.</param>
    /// <param name="topic">What the click switches off, or <see langword="null"/> for the mail type.</param>
    /// <returns>The address, a POST without page, sign-in or redirect.</returns>
    public Uri Create(MailRecipient recipient, string template, Guid? tenantId = null, string? topic = null)
    {
        ArgumentNullException.ThrowIfNull(recipient);
        ArgumentException.ThrowIfNullOrWhiteSpace(template);
        var settings = options.Value;
        var payload = new Payload(recipient, template, settings.UnsubscribeScope, tenantId, topic);
        var token = vault.Protect(JsonSerializer.Serialize(payload));
        return new Uri(settings.AppUrl!, $"{settings.UnsubscribePath}?token={Uri.EscapeDataString(token)}");
    }

    /// <summary>Reads a token.</summary>
    /// <param name="token">The <c>token</c> of the address.</param>
    /// <returns>The request, or <see langword="null"/> when the token is not ours.</returns>
    public MailUnsubscription? TryRead(string token)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<Payload>(vault.Unprotect(token));
            return payload is { Recipient: not null, Template: not null }
                ? new MailUnsubscription(payload.Recipient, payload.Template, payload.Scope, payload.TenantId)
                {
                    Topic = payload.Topic,
                }
                : null;
        }
        catch (Exception exception) when (exception is InvalidOperationException or JsonException or FormatException)
        {
            return null;
        }
    }
}
