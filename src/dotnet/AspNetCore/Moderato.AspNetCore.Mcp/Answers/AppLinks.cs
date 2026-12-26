using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.AspNetCore.Units;
using Moderato.Context;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.AspNetCore.Mcp;

/// <summary>For a tool about something only a person does (<c>[OnlyInApp]</c>): sends the user to the page in the app,
/// in the tenant and unit of the call. Scoped.</summary>
public sealed class AppLinks
{
    private const string OnlyInApp = "mcp.only-in-app";

    private readonly IServiceProvider _services;

    internal AppLinks(IServiceProvider services) => _services = services;

    /// <summary>The answer "do this in the app". Fails when the endpoint has a host of its own and
    /// <see cref="ModeratoMcpOptions.AppAddress"/> is not set.</summary>
    /// <param name="instruction">What the user does on the page, in the words of the page.</param>
    /// <param name="localPath">The page, as in the app's own routes: without tenant or unit; escaped.</param>
    /// <param name="cancellationToken">Cancels the lookup of the tenant and the unit.</param>
    public async Task<InAppAction> DoInAppAsync(
        string instruction,
        string localPath,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction);
        ArgumentException.ThrowIfNullOrWhiteSpace(localPath);
        if (localPath[0] != '/' || localPath.StartsWith("//", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"'{localPath}' is not a path of the app: start with one '/'.",
                nameof(localPath));
        }

        var tenant = await FindTenantAsync(cancellationToken);
        var units = await FindUnitsAsync(cancellationToken);
        var tenantPath = tenant is null
            ? string.Empty
            : _services.GetRequiredService<TenantLinks>().PathOf(tenant.Slug, string.Empty);
        var unitPath = units.Count > 0 && _services.GetService<UnitLinks>() is { } links
            ? await links.PathOfAsync(units[0].Id, string.Empty, cancellationToken)
            : string.Empty;
        return new InAppAction
        {
            Message = _services.GetRequiredService<IStringLocalizerFactory>().Create(typeof(AppLinks))[OnlyInApp],
            Instruction = instruction,
            Link = new Uri($"{RootOf(tenant, tenantPath, unitPath)}{tenantPath}{unitPath}{localPath}"),
            Tenant = tenant?.Name,
            Unit = units.Count > 0 ? string.Join(" / ", units.Reverse().Select(unit => unit.Name)) : null,
        };
    }

    private async Task<TenantInfo?> FindTenantAsync(CancellationToken cancellationToken) =>
        _services.GetService<ITenantContext>()?.TenantId is { } id
            ? await _services.GetRequiredService<ITenantCatalog>().FindAsync(id, cancellationToken)
            : null;

    // The unit itself first.
    private async Task<IReadOnlyList<UnitNode>> FindUnitsAsync(CancellationToken cancellationToken) =>
        _services.GetService<ICurrentOrigin>()?.Origin.UnitId is { } id && _services.GetService<IUnitTree>() is { } tree
            ? (await tree.GetAsync(cancellationToken)).WithAbove(UnitId.From(id))
            : [];

    private string RootOf(TenantInfo? tenant, string tenantPath, string unitPath)
    {
        if (_services.GetRequiredService<IOptions<ModeratoMcpOptions>>().Value.AppAddress is { } address)
            return address.Replace("{tenant}", tenant?.Slug.Value, StringComparison.Ordinal).TrimEnd('/');

        var context = _services.GetRequiredService<IHttpContextAccessor>().HttpContext
            ?? throw new InvalidOperationException("A link into the app is made during a call.");
        if (context.GetEndpoint()?.Metadata.GetMetadata<IHostMetadata>() is { Hosts.Count: > 0 })
        {
            throw new InvalidOperationException(
                "This MCP endpoint has a host of its own, so the address of the app is not known: choose "
                + "AddModeratoMcp(mcp => mcp.AppAddress = \"https://app.example.com\").");
        }

        // The address of the call may name the tenant and the unit already.
        var request = context.Request;
        var pathBase = Without(Without(request.PathBase.ToUriComponent(), unitPath), tenantPath);
        return $"{request.Scheme}://{request.Host.ToUriComponent()}{pathBase}";
    }

    private static string Without(string path, string end) =>
        path.EndsWith(end, StringComparison.OrdinalIgnoreCase) ? path[..^end.Length] : path;
}
