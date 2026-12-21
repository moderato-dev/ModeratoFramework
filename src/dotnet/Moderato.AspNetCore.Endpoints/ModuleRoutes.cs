using System.Buffers;
using System.Globalization;
using Microsoft.Extensions.Configuration;
using Moderato.Modularity;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>
/// Where the host mounts a module (<see cref="EndpointRouteBuilderExtensions.MapModules"/>). A module maps only
/// relative routes; the host decides the prefix: <see cref="DefaultPrefix"/>, unless its configuration sets
/// <see cref="ConfigurationKey"/>.
/// </summary>
public static class ModuleRoutes
{
    /// <summary>The prefix of every module's default route: <c>/api</c>.</summary>
    public const string ApiPrefix = "/api";

    /// <summary>
    /// The space of the framework modules (<see cref="IFrameworkModule"/>): <c>/api/moderato</c>. App modules cannot
    /// mount there.
    /// </summary>
    public const string FrameworkPrefix = ApiPrefix + "/moderato";

    private static readonly SearchValues<char> SegmentCharacters =
        SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._~");

    /// <summary>
    /// The default prefix of a module, from its camelCase name in kebab-case: <c>banking</c> → <c>/api/banking</c>,
    /// <c>customerCare</c> → <c>/api/customer-care</c>; a framework module (<see cref="IFrameworkModule"/>) goes under
    /// <see cref="FrameworkPrefix"/>: <c>audit</c> → <c>/api/moderato/audit</c>.
    /// </summary>
    /// <param name="module">The module.</param>
    /// <returns>The prefix, starting with <c>/</c>.</returns>
    public static string DefaultPrefix(IModule module)
    {
        ArgumentNullException.ThrowIfNull(module);
        ArgumentException.ThrowIfNullOrEmpty(module.Name, nameof(module));
        return (module is IFrameworkModule ? FrameworkPrefix : ApiPrefix) + "/" + ModuleNames.ToKebabCase(module.Name);
    }

    /// <summary>
    /// The configuration key that overrides a module's prefix: <c>Moderato:Modules:{moduleName}:RoutePrefix</c>. A
    /// literal absolute path (<c>/back-office/banking</c>), or empty (or <c>/</c>) to mount the module at the root,
    /// e.g. in its own service behind a gateway.
    /// </summary>
    /// <param name="moduleName">The module name (<c>IModule.Name</c>).</param>
    /// <returns>The configuration key.</returns>
    public static string ConfigurationKey(string moduleName)
    {
        ArgumentException.ThrowIfNullOrEmpty(moduleName);
        return string.Create(CultureInfo.InvariantCulture, $"Moderato:Modules:{moduleName}:RoutePrefix");
    }

    /// <summary>
    /// The prefix the host mounts a module at: the configured one (<see cref="ConfigurationKey"/>), else
    /// <see cref="DefaultPrefix"/>. A configured prefix that is not a literal absolute path, or an app module at or
    /// under <see cref="FrameworkPrefix"/>, is an <see cref="InvalidOperationException"/>.
    /// </summary>
    /// <param name="module">The module.</param>
    /// <param name="configuration">The host's configuration; <see langword="null"/>: the default.</param>
    /// <returns>The prefix: empty for the root, else starting with <c>/</c> and without a trailing <c>/</c>.</returns>
    public static string Prefix(IModule module, IConfiguration? configuration)
    {
        ArgumentNullException.ThrowIfNull(module);
        var key = ConfigurationKey(module.Name);
        var configured = configuration?[key];
        var prefix = configured is null ? DefaultPrefix(module) : configured.TrimEnd('/');
        if (prefix.Length > 0 && !IsLiteralAbsolutePath(prefix))
        {
            throw new InvalidOperationException(
                $"{key} is '{configured}': use a literal absolute path such as '/back-office/{module.Name}', or empty "
                + "for the root.");
        }

        if (module is not IFrameworkModule && IsAtOrUnder(prefix, FrameworkPrefix))
        {
            throw new InvalidOperationException(
                $"Module '{module.Name}' would mount at '{prefix}', in the space of the framework modules "
                + $"({FrameworkPrefix}): rename the module or set {key}.");
        }

        return prefix;
    }

    /// <summary>
    /// Whether <paramref name="prefix"/> equals <paramref name="other"/> or lies under it, segment by segment.
    /// </summary>
    internal static bool IsAtOrUnder(string prefix, string other) =>
        string.Equals(prefix, other, StringComparison.OrdinalIgnoreCase)
        || (other.Length > 0 && prefix.StartsWith(other + "/", StringComparison.OrdinalIgnoreCase));

    private static bool IsLiteralAbsolutePath(string prefix) =>
        prefix[0] == '/' && prefix[1..].Split('/').All(
            segment => segment.Length > 0 && !segment.AsSpan().ContainsAnyExcept(SegmentCharacters));
}
