namespace Moderato.Mail.Abstractions;

/// <summary>Who gets a mail. The <see cref="Kind"/> picks the language resolver: a user from the user table, a customer
/// from the app's own data.</summary>
/// <param name="Kind">The recipient kind (<c>user</c>, <c>customer</c>).</param>
/// <param name="Id">The ID of the recipient within its kind; the language resolver looks it up.</param>
/// <param name="Address">The mail address.</param>
public sealed record MailRecipient(string Kind, string Id, string Address)
{
    /// <summary>The name shown in the mail and its To line.</summary>
    public string? DisplayName { get; init; }

    /// <summary>The time zone (IANA) for dates in the mail.</summary>
    public string? TimeZone { get; init; }

    /// <summary>A recipient of kind <c>user</c>.</summary>
    /// <param name="id">The user ID.</param>
    /// <param name="address">The mail address.</param>
    /// <param name="displayName">The name.</param>
    /// <returns>The recipient.</returns>
    public static MailRecipient User(string id, string address, string? displayName = null) =>
        new("user", id, address) { DisplayName = displayName };
}
