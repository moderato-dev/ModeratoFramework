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
    IOptions<WorkOriginOptions> origins,
    IHostEnvironment environment
) : IApplications
{
    private const int ClientIdMaxLength = 100;
    private const int MaxSaves = 20;
    private const int MaxPauseMilliseconds = 100;

    private string OwnName => origins.Value.Application ?? environment.ApplicationName;

    public async Task RegisterAsync(ApplicationRegistration application, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(application);
        Validate(application);
        for (var save = 1; ; save++)
        {
            try
            {
                await SaveAsync(application, ct);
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
            found.Add(new ApplicationRegistration(descriptor.ClientId!, ApplicationKinds.In(descriptor.Properties))
            {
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

    // A scope of its own: a failed save leaves the DbContext unusable.
    private async Task SaveAsync(ApplicationRegistration application, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var stored = await manager.FindByClientIdAsync(application.ClientId, ct);
        var descriptor = new OpenIddictApplicationDescriptor { ClientType = ClientTypes.Public };
        if (stored is null)
        {
            Fill(descriptor, application);
            await manager.CreateAsync(descriptor, ct);
            return;
        }

        var current = new OpenIddictApplicationDescriptor();
        await manager.PopulateAsync(current, stored, ct);
        await manager.PopulateAsync(descriptor, stored, ct);
        Fill(descriptor, application);
        if (!IsSame(current, descriptor))
            await manager.UpdateAsync(stored, descriptor, ct);
    }

    // Everything that Fill sets.
    private static bool IsSame(OpenIddictApplicationDescriptor current, OpenIddictApplicationDescriptor wanted) =>
        current.ClientId == wanted.ClientId
        && current.DisplayName == wanted.DisplayName
        && current.ConsentType == wanted.ConsentType
        && ApplicationKinds.In(current.Properties) == ApplicationKinds.In(wanted.Properties)
        && current.RedirectUris.SetEquals(wanted.RedirectUris)
        && current.Permissions.SetEquals(wanted.Permissions);

    private void Fill(OpenIddictApplicationDescriptor descriptor, ApplicationRegistration application)
    {
        descriptor.ClientId = application.ClientId;
        descriptor.DisplayName = application.DisplayName;
        descriptor.ConsentType = application.IsTrusted ? ConsentTypes.Implicit : ConsentTypes.Explicit;
        descriptor.RedirectUris.Clear();
        descriptor.RedirectUris.UnionWith(application.RedirectUris);
        ApplicationKinds.Set(descriptor.Properties, application.Kind);
        descriptor.Permissions.Clear();
        if (IsOwn(application))
            return;

        descriptor.Permissions.UnionWith(
        [
            Permissions.Endpoints.Authorization,
            Permissions.Endpoints.Token,
            Permissions.Endpoints.Revocation,
            Permissions.GrantTypes.AuthorizationCode,
            Permissions.GrantTypes.RefreshToken,
            Permissions.ResponseTypes.Code,
            .. application.PermissionGroups.Select(group => Permissions.Prefixes.Scope + group),
        ]);
    }
}
