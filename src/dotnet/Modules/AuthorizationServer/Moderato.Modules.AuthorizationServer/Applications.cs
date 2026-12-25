using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.MultiTenancy;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;
using static OpenIddict.Abstractions.OpenIddictExceptions;

namespace Moderato.Modules.AuthorizationServer;

[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class Applications(
    IServiceScopeFactory scopes,
    PermissionGroups groups,
    McpClientAccess access,
    IOptions<WorkOriginOptions> origins,
    IHostEnvironment environment
) : IApplications
{
    public const int ClientIdMaxLength = 100;
    private const int MaxSaves = 20;
    private const int MaxPauseMilliseconds = 100;

    private string OwnName => origins.Value.Application ?? environment.ApplicationName;

    public async Task RegisterAsync(ApplicationRegistration application, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(application);
        Validate(application);
        await SaveAsync(application.ClientId, descriptor => Fill(descriptor, application), ct);
    }

    // A scope per try: a failed save leaves the DbContext unusable.
    public async Task SaveAsync(string clientId, Action<OpenIddictApplicationDescriptor> fill, CancellationToken ct)
    {
        for (var save = 1; ; save++)
        {
            try
            {
                await TrySaveAsync(clientId, fill, ct);
                return;
            }
            catch (Exception exception) when (save < MaxSaves
                && exception is (DbUpdateException or ConcurrencyException or ValidationException))
            {
                // Another instance may have registered it at the same moment.
                await Task.Delay(Pause(), ct);
            }
        }
    }

    public async Task<IReadOnlyList<ApplicationRegistration>> ListAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var found = new List<ApplicationRegistration>();
        await foreach (var stored in manager.ListAsync(cancellationToken: ct))
        {
            var descriptor = new OpenIddictApplicationDescriptor();
            await manager.PopulateAsync(descriptor, stored, ct);
            var source = SelfRegistration.In(descriptor.Properties)?.Source ?? ClientSource.App;
            found.Add(new ApplicationRegistration(descriptor.ClientId!, ApplicationKinds.In(descriptor.Properties))
            {
                IsSelfRegistered = source != ClientSource.App,
                IsVerified = access.IsVerified(new McpClient(descriptor.ClientId!, source)),
                DisplayName = descriptor.DisplayName,
                RedirectUris = [.. descriptor.RedirectUris],
                PermissionGroups = [.. descriptor.Permissions
                    .Where(permission => permission.StartsWith(Permissions.Prefixes.Scope, StringComparison.Ordinal))
                    .Select(permission => permission[Permissions.Prefixes.Scope.Length..])],
                IsTrusted = descriptor.ConsentType == ConsentTypes.Implicit,
            });
        }

        return found;
    }

    public async Task<bool> RemoveAsync(string clientId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientId);
        await using var scope = scopes.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        if (await manager.FindByClientIdAsync(clientId, ct) is not { } stored)
            return false;

        await manager.DeleteAsync(stored, ct);
        return true;
    }

    [SuppressMessage(
        "Security",
        "CA5394:Do not use insecure randomness",
        Justification = "Spreads the instances; not a secret.")]
    private static int Pause() => Random.Shared.Next(MaxPauseMilliseconds);

    private void Validate(ApplicationRegistration application)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(application.ClientId);
        if (application.ClientId.Length > ClientIdMaxLength)
            throw Invalid($"The client ID has at most {ClientIdMaxLength} characters.");

        if (!Enum.IsDefined(application.Kind))
            throw Invalid("Choose the kind of the application.");

        if (application.PermissionGroups.FirstOrDefault(group => !groups.Names.Contains(group)) is { } unknown)
            throw Invalid($"The app has no permission group '{unknown}': add it with server.AddPermissionGroup(...).");

        if (IsOwn(application))
        {
            if (application.Kind != ApplicationKind.WebApplication || application.RedirectUris.Count > 0)
                throw Invalid(
                    $"'{application.ClientId}' is the app itself: a web application without redirect addresses.");
        }
        else if (application.RedirectUris.Count == 0 || application.RedirectUris.Any(uri => !uri.IsAbsoluteUri))
        {
            throw Invalid("The application needs a redirect address, and every address must be absolute.");
        }

        ArgumentException Invalid(string message) => new(message, nameof(application));
    }

    // The audit names the app itself so: another program must not pass for it.
    private bool IsOwn(ApplicationRegistration application) =>
        string.Equals(application.ClientId, OwnName, StringComparison.OrdinalIgnoreCase);

    private async Task TrySaveAsync(
        string clientId,
        Action<OpenIddictApplicationDescriptor> fill,
        CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var stored = await manager.FindByClientIdAsync(clientId, ct);
        var descriptor = new OpenIddictApplicationDescriptor { ClientId = clientId, ClientType = ClientTypes.Public };
        if (stored is null)
        {
            fill(descriptor);
            await manager.CreateAsync(descriptor, ct);
            return;
        }

        var current = new OpenIddictApplicationDescriptor();
        await manager.PopulateAsync(current, stored, ct);
        await manager.PopulateAsync(descriptor, stored, ct);
        fill(descriptor);
        if (!IsSame(current, descriptor))
            await manager.UpdateAsync(stored, descriptor, ct);
    }

    // Everything that is set here or by SelfRegisteredClients.
    private static bool IsSame(OpenIddictApplicationDescriptor current, OpenIddictApplicationDescriptor wanted) =>
        current.DisplayName == wanted.DisplayName
        && current.ConsentType == wanted.ConsentType
        && current.ApplicationType == wanted.ApplicationType
        && SelfRegistration.In(current.Properties) == SelfRegistration.In(wanted.Properties)
        && ApplicationKinds.In(current.Properties) == ApplicationKinds.In(wanted.Properties)
        && current.RedirectUris.SetEquals(wanted.RedirectUris)
        && current.Permissions.SetEquals(wanted.Permissions);

    private void Fill(OpenIddictApplicationDescriptor descriptor, ApplicationRegistration application)
    {
        descriptor.DisplayName = application.DisplayName;
        descriptor.ConsentType = application.IsTrusted ? ConsentTypes.Implicit : ConsentTypes.Explicit;
        descriptor.RedirectUris.Clear();
        descriptor.RedirectUris.UnionWith(application.RedirectUris);
        ApplicationKinds.Set(descriptor.Properties, application.Kind);
        SelfRegistration.Remove(descriptor.Properties);
        if (IsOwn(application))
            descriptor.Permissions.Clear();
        else
            SetPermissions(descriptor, application.PermissionGroups);
    }

    public static void SetPermissions(OpenIddictApplicationDescriptor descriptor, IEnumerable<string> groups)
    {
        descriptor.Permissions.Clear();
        descriptor.Permissions.UnionWith(
        [
            Permissions.Endpoints.Authorization,
            Permissions.Endpoints.Token,
            Permissions.Endpoints.Revocation,
            Permissions.GrantTypes.AuthorizationCode,
            Permissions.GrantTypes.RefreshToken,
            Permissions.ResponseTypes.Code,
            .. groups.Select(group => Permissions.Prefixes.Scope + group),
        ]);
    }
}
