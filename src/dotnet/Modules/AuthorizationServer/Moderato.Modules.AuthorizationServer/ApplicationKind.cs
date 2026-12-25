using System.Text.Json;
using System.Text.Json.Serialization;
using Moderato.Context;

namespace Moderato.Modules.AuthorizationServer;

/// <summary>What kind of application calls the app; it decides the channel the audit records.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ApplicationKind>))]
public enum ApplicationKind
{
    /// <summary>A web application, the app itself included; channel <c>web</c>.</summary>
    WebApplication,

    /// <summary>An AI product that uses the app's tools (MCP); channel <c>mcp</c>.</summary>
    McpClient,

    /// <summary>Any other program that calls the API; channel <c>api</c>.</summary>
    ApiClient,

    /// <summary>A personal key of one user (<see cref="IPersonalKeys"/>); channel <c>api</c>, or <c>mcp</c> on an MCP
    /// endpoint. Not registered with <see cref="IApplications"/>.</summary>
    PersonalKey,
}

internal static class ApplicationKinds
{
    public const string ChannelClaimType = "moderato_channel";

    private const string Property = "moderato_kind";

    public static string ChannelOf(ApplicationKind kind) => kind switch
    {
        ApplicationKind.WebApplication => WorkChannels.Web,
        ApplicationKind.McpClient => WorkChannels.Mcp,
        _ => WorkChannels.Api,
    };

    public static void Set(IDictionary<string, JsonElement> properties, ApplicationKind kind) =>
        properties[Property] = JsonSerializer.SerializeToElement(kind.ToString());

    // A client that was registered straight in OpenIddict has no kind.
    public static ApplicationKind In(IReadOnlyDictionary<string, JsonElement> properties) =>
        properties.TryGetValue(Property, out var value)
        && Enum.TryParse<ApplicationKind>(value.GetString(), out var kind)
            ? kind
            : ApplicationKind.ApiClient;
}
