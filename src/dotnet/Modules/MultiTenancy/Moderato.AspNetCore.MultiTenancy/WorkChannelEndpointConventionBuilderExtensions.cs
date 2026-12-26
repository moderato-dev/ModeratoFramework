using Microsoft.AspNetCore.Builder;
using Moderato.Context;

namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>The channel of endpoints that serve one channel only.</summary>
public static class WorkChannelEndpointConventionBuilderExtensions
{
    /// <summary>Work that comes in through these endpoints has this <see cref="WorkOrigin.Channel"/>, e.g.
    /// <see cref="WorkChannels.Mcp"/> on the MCP endpoint.</summary>
    /// <typeparam name="TBuilder">An endpoint or group builder.</typeparam>
    /// <param name="builder">The builder.</param>
    /// <param name="channel">One of <see cref="WorkChannels"/>.</param>
    public static TBuilder WithWorkChannel<TBuilder>(this TBuilder builder, string channel)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(channel);
        return builder.WithMetadata(new WorkChannelMetadata(channel));
    }
}

internal sealed record WorkChannelMetadata(string Channel);
