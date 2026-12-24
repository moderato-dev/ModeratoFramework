using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Moderato.Context;

namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>Where the request's <see cref="WorkOrigin"/> comes from. A session or a request without a client ID is the
/// app itself over <see cref="WorkChannels.Web"/>; a token with a client ID is that client over
/// <see cref="WorkChannels.Api"/>, unless <c>WithWorkChannel</c>, <see cref="ClientChannels"/> or
/// <see cref="ChannelClaimType"/> says otherwise, in that order.</summary>
public sealed class WorkOriginOptions
{
    /// <summary>The name of the app itself; default the host's application name.</summary>
    public string? Application { get; set; }

    /// <summary>The claim with the session ID; <c>AddModeratoBff</c> sets it.</summary>
    public string? SessionIdClaimType { get; set; }

    /// <summary>The claims with the client ID of a token, tried in order.</summary>
    public IList<string> ClientIdClaimTypes { get; } = ["client_id", "azp", "appid"];

    /// <summary>The claim with the channel of a token's client; <c>AddAuthorizationServerModule</c> sets it.</summary>
    public string? ChannelClaimType { get; set; }

    /// <summary>The claim with the ID of the user the caller acts for.</summary>
    public string ActingForUserIdClaimType { get; set; } = "acting_for";

    /// <summary>The channel per client ID, for clients that are not plain API clients
    /// (<c>["tickets-app"] = WorkChannels.Mobile</c>).</summary>
    public IDictionary<string, string> ClientChannels { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    internal WorkOrigin OriginOf(HttpContext context, string ownApplication)
    {
        var user = context.User;
        var sessionId = SessionIdClaimType is { } type ? Value(user, type) : null;
        var clientId = sessionId is null
            ? ClientIdClaimTypes.Select(claim => Value(user, claim)).FirstOrDefault(id => id is not null)
            : null;
        return new WorkOrigin
        {
            Application = clientId ?? ownApplication,
            Channel = context.GetEndpoint()?.Metadata.GetMetadata<WorkChannelMetadata>()?.Channel
                ?? (clientId is null ? WorkChannels.Web : ChannelOf(user, clientId)),
            SessionId = sessionId,
            ActingForUserId = Value(user, ActingForUserIdClaimType),
        };
    }

    private string ChannelOf(ClaimsPrincipal user, string clientId)
    {
        if (ClientChannels.TryGetValue(clientId, out var channel))
            return channel;

        return (ChannelClaimType is { } type ? Value(user, type) : null) ?? WorkChannels.Api;
    }

    private static string? Value(ClaimsPrincipal user, string claimType) =>
        user.FindFirst(claimType)?.Value is { Length: > 0 } value ? value : null;
}
