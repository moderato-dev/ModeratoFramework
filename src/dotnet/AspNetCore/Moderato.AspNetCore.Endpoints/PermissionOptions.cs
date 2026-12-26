using Microsoft.AspNetCore.Http;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>
/// Options of the permission policies (<see cref="PermissionServiceCollectionExtensions.AddPermissions"/>).
/// </summary>
public sealed class PermissionOptions
{
    private readonly List<string> _permissions = [];
    private readonly Dictionary<string, PermissionEffect> _effects = new(StringComparer.Ordinal);
    private readonly List<Func<object, IServiceProvider?>> _requests = [];

    /// <summary>
    /// The claim that carries a permission, one claim per permission. Default <c>permission</c>, as the test sign-in of
    /// <c>Moderato.Testing.Integration</c> issues it. Set it to what the identity provider (or a claims transformation)
    /// issues.
    /// </summary>
    public string ClaimType { get; set; } = "permission";

    /// <summary>The declared permissions, in the order declared, without duplicates.</summary>
    public IReadOnlyList<string> Permissions => _permissions;

    /// <summary>For a protocol that authorizes with its own request instead of the <see cref="HttpContext"/> (MCP):
    /// where the services of such a request are, so a permission asks the roles on the unit of the request there
    /// too.</summary>
    /// <typeparam name="TRequest">What the protocol passes as authorization resource.</typeparam>
    /// <param name="services">The services of the HTTP request behind it.</param>
    public void AddRequest<TRequest>(Func<TRequest, IServiceProvider?> services)
        where TRequest : class
    {
        ArgumentNullException.ThrowIfNull(services);
        _requests.Add(resource => resource is TRequest request ? services(request) : null);
    }

    /// <summary>Says what the use cases behind these permissions do at most; the permission groups of the authorization
    /// server do it for theirs. A permission named twice keeps the smallest effect: it is the same permission in a
    /// larger group.</summary>
    /// <param name="effect">What they do at most.</param>
    /// <param name="permissions">The permissions.</param>
    public void SetEffect(PermissionEffect effect, params IEnumerable<string> permissions)
    {
        ArgumentNullException.ThrowIfNull(permissions);
        foreach (var permission in permissions)
            _effects[permission] = EffectOf(permission) is { } known && known < effect ? known : effect;
    }

    /// <summary>What the use cases behind <paramref name="permission"/> do at most; <c>null</c>: nobody said.</summary>
    public PermissionEffect? EffectOf(string permission) =>
        _effects.TryGetValue(permission, out var effect) ? effect : null;

    internal IServiceProvider? ServicesOf(object? resource) =>
        resource switch
        {
            null => null,
            HttpContext http => http.RequestServices,
            _ => _requests.Select(services => services(resource)).FirstOrDefault(services => services is not null),
        };

    internal void Add(IEnumerable<string> permissions)
    {
        foreach (var permission in permissions)
        {
            if (!_permissions.Contains(permission, StringComparer.Ordinal))
                _permissions.Add(permission);
        }
    }
}
