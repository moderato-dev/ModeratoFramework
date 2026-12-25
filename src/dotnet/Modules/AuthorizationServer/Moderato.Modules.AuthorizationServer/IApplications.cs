namespace Moderato.Modules.AuthorizationServer;

/// <summary>The one place to register, change and remove the applications that call the app; AI products can also
/// register themselves (<see cref="McpClientSettings"/>). Each is an OAuth client;
/// its client ID is the <c>application</c> of the audit.</summary>
public interface IApplications
{
    /// <summary>Registers the application, or changes the one with this client ID. Taken away permission groups stop at
    /// its next token; new ones count for new connections. Safe to call at every start, on several instances.</summary>
    /// <exception cref="ArgumentException">The registration is not valid.</exception>
    Task RegisterAsync(ApplicationRegistration application, CancellationToken ct);

    /// <summary>Every registered application.</summary>
    Task<IReadOnlyList<ApplicationRegistration>> ListAsync(CancellationToken ct);

    /// <summary>Removes an application and ends all its connections.</summary>
    /// <returns><see langword="false"/> when there is no such application.</returns>
    Task<bool> RemoveAsync(string clientId, CancellationToken ct);
}

/// <summary>An application that may call the app as one of its users.</summary>
/// <param name="ClientId">Its OAuth client ID, at most 100 characters. The name of the app itself is only for its own
/// web application, which uses the session and gets no tokens: it has no redirect addresses.</param>
/// <param name="Kind">What kind of application it is.</param>
public sealed record ApplicationRegistration(string ClientId, ApplicationKind Kind)
{
    /// <summary>The name people see.</summary>
    public string? DisplayName { get; init; }

    /// <summary>Where the browser may go back to after connecting; at least one.</summary>
    public IReadOnlyList<Uri> RedirectUris { get; init; } = [];

    /// <summary>The permission groups it may ask for (<c>AddPermissionGroup</c>). A connection has only those it asked
    /// for. One that registered itself may ask for every group the app has.</summary>
    public IReadOnlyList<string> PermissionGroups { get; init; } = [];

    /// <summary>It connects without asking the user, so only for an application of your own. For any other
    /// one the user chooses its permission groups first.</summary>
    public bool IsTrusted { get; init; }

    /// <summary>An MCP client that registered itself. Read only: <c>RegisterAsync</c> never sets it.</summary>
    public bool IsSelfRegistered { get; init; }

    /// <summary>Whether <see cref="DisplayName"/> can be believed: the app registered it, or the product is on
    /// the platform's allow-list. When not, show the name as not verified, next to the client ID or the host of the
    /// redirect address. Only read: <c>RegisterAsync</c> ignores it.</summary>
    public bool IsVerified { get; init; }
}
