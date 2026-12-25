using System.Diagnostics.CodeAnalysis;

namespace Moderato.Modules.Identity.AccountMail;

/// <summary>Who can accept an invitation. There is no default: the app chooses.</summary>
[SuppressMessage("Design", "CA1008", Justification = "Zero is no choice, and the app must choose.")]
public enum InvitationAcceptance
{
    /// <summary>Recommended: only a sign-in whose verified email address is the invited one.</summary>
    OnlyInvitedAddress = 1,

    /// <summary>Whoever has the link, with any address: for people whose sign-in has another address than their
    /// mail.</summary>
    AnyoneWithLink = 2,
}

/// <summary>Settings of the invitations.</summary>
public sealed class InvitationOptions
{
    /// <summary>How long a link works; sending again starts a new period.</summary>
    public TimeSpan LinksExpireAfter { get; set; } = TimeSpan.FromDays(7);

    internal InvitationAcceptance AcceptedBy { get; set; }
}
