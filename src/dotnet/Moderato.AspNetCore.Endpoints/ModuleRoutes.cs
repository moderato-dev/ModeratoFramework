using System.Buffers;
using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>
/// Where the host mounts a module (<see cref="EndpointRouteBuilderExtensions.MapModules"/>). A module maps only relative routes;
/// the host decides the prefix: <see cref="DefaultPrefix"/>, unless its configuration sets <see cref="ConfigurationKey"/>.
/// </summary>
public static class ModuleRoutes
{
    /// <summary>The prefix of every module's default route: <c>/api</c>.</summary>
    public const string ApiPrefix = "/api";

    /// <summary>The prefix of a framework module's default route (name <c>moderato…</c>): <c>/api/moderato</c>.</summary>
    public const string FrameworkPrefix = ApiPrefix + "/moderato";

    private const string FrameworkNamePrefix = "moderato";

    private static readonly SearchValues<char> SegmentCharacters =
        SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._~");

    /// <summary>
    /// The default prefix of a module, from its camelCase name in kebab-case: <c>banking</c> → <c>/api/banking</c>,
    /// <c>customerCare</c> → <c>/api/customer-care</c>; a framework module (<c>moderato</c> + an upper-case letter)
    /// goes under <see cref="FrameworkPrefix"/>: <c>moderatoPlatform</c> → <c>/api/moderato/platform</c>.
    /// </summary>
    /// <param name="moduleName">The module name (<c>IModule.Name</c>).</param>
    /// <returns>The prefix, starting with <c>/</c>.</returns>
    public static string DefaultPrefix(string moduleName)
    {
        ArgumentException.ThrowIfNullOrEmpty(moduleName);
        return IsFrameworkModule(moduleName)
            ? FrameworkPrefix + "/" + ModuleNames.ToKebabCase(moduleName[FrameworkNamePrefix.Length..])
            : ApiPrefix + "/" + ModuleNames.ToKebabCase(moduleName);
    }

    /// <summary>
    /// The configuration key that overrides a module's prefix: <c>Moderato:Modules:{moduleName}:RoutePrefix</c>. A literal absolute
    /// path (<c>/back-office/banking</c>), or empty (or <c>/</c>) to mount the module at the root, e.g. in its own service behind a gateway.
    /// </summary>
    /// <param name="moduleName">The module name (<c>IModule.Name</c>).</param>
    /// <returns>The configuration key.</returns>
    public static string ConfigurationKey(string moduleName)
    {
        ArgumentException.ThrowIfNullOrEmpty(moduleName);
        return string.Create(CultureInfo.InvariantCulture, $"Moderato:Modules:{moduleName}:RoutePrefix");
    }

    /// <summary>
    /// The prefix the host mounts a module at: the configured one (<see cref="ConfigurationKey"/>), else <see cref="DefaultPrefix"/>.
    /// A configured prefix that is not a literal absolute path is an <see cref="InvalidOperationException"/>.
    /// </summary>
    /// <param name="moduleName">The module name (<c>IModule.Name</c>).</param>
    /// <param name="configuration">The host's configuration; <see langword="null"/>: the default.</param>
    /// <returns>The prefix: empty for the root, else starting with <c>/</c> and without a trailing <c>/</c>.</returns>
    public static string Prefix(string moduleName, IConfiguration? configuration)
    {
        var key = ConfigurationKey(moduleName);
        var configured = configuration?[key];
        if (configured is null)
            return DefaultPrefix(moduleName);

        var prefix = configured.TrimEnd('/');
        if (prefix.Length > 0 && !IsLiteralAbsolutePath(prefix))
        {
            throw new InvalidOperationException(
                $"{key} is '{configured}': use a literal absolute path such as '/back-office/{moduleName}', or empty for the root.");
        }

        return prefix;
    }

    private static bool IsFrameworkModule(string moduleName) =>
        moduleName.Length > FrameworkNamePrefix.Length
        && moduleName.StartsWith(FrameworkNamePrefix, StringComparison.Ordinal)
        && char.IsAsciiLetterUpper(moduleName[FrameworkNamePrefix.Length]);

    private static bool IsLiteralAbsolutePath(string prefix) =>
        prefix[0] == '/' && prefix[1..].Split('/').All(segment => segment.Length > 0 && !segment.AsSpan().ContainsAnyExcept(SegmentCharacters));
}
