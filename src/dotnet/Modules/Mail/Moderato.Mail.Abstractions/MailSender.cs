using System.Text.Json.Serialization;

namespace Moderato.Mail.Abstractions;

/// <summary>Who a mail is from: the system profile, a named profile or on behalf of a user. The user is only ever the
/// Reply-To, never the From address (no spoofing).</summary>
public sealed record MailSender
{
    [JsonConstructor]
    private MailSender()
    {
    }

    /// <summary>The fixed profile of the app (<c>MailOptions.System</c>).</summary>
    public static MailSender System { get; } = new() { Profile = "system" };

    /// <summary>The name of the profile; <c>system</c> for <see cref="System"/>.</summary>
    [JsonInclude]
    public string Profile { get; private init; } = "system";

    /// <summary>The user the mail is sent for; <see langword="null"/> unless <see cref="OnBehalfOf"/>.</summary>
    [JsonInclude]
    public MailRecipient? User { get; private init; }

    /// <summary>A profile of <c>MailOptions.Profiles</c> (support, billing) with its own From and Reply-To.</summary>
    /// <param name="name">The profile name.</param>
    /// <returns>The sender.</returns>
    public static MailSender Named(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new() { Profile = name };
    }

    /// <summary>"Tim via App": From is the system address with the name of the user, Reply-To is the user.</summary>
    /// <param name="user">The user.</param>
    /// <returns>The sender.</returns>
    public static MailSender OnBehalfOf(MailRecipient user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return new() { Profile = "system", User = user };
    }
}

/// <summary>A configured sender: the address and name in From, and where replies go.</summary>
/// <param name="Address">The From address.</param>
public sealed record SenderProfile(string Address)
{
    /// <summary>The From name.</summary>
    public string? DisplayName { get; init; }

    /// <summary>The Reply-To address; <see langword="null"/> = replies go to <see cref="Address"/>.</summary>
    public string? ReplyTo { get; init; }
}
