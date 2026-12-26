namespace Moderato.Context;

/// <summary>The values of <see cref="WorkOrigin.Channel"/>.</summary>
public static class WorkChannels
{
    /// <summary>The web app.</summary>
    public const string Web = "web";

    /// <summary>An API client with its own token.</summary>
    public const string Api = "api";

    /// <summary>A mobile app.</summary>
    public const string Mobile = "mobile";

    /// <summary>The MCP server.</summary>
    public const string Mcp = "mcp";
}
