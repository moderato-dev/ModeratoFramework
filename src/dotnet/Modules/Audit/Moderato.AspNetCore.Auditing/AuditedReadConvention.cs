using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Moderato.Auditing;
using Moderato.Auditing.Primitives;

namespace Moderato.AspNetCore.Auditing;

/// <summary>
/// Convention check for read audit: an endpoint that returns an entity the policy audits at
/// <see cref="AuditLevel.Reads"/> must be mapped with <c>.AuditedRead(...)</c>. Use it in a convention test over the
/// app's endpoints.
/// </summary>
public static class AuditedReadConvention
{
    /// <summary>Finds endpoints that return a read-audited entity without <c>.AuditedRead(...)</c>.</summary>
    /// <param name="endpoints">The app's endpoints (<c>EndpointDataSource.Endpoints</c>).</param>
    /// <param name="policy">The audit policy.</param>
    /// <param name="entityTypes">The response type (DTO) of each entity: module and entity type key.</param>
    /// <returns>The display name of each offender; empty when all is audited.</returns>
    public static IReadOnlyList<string> FindUnaudited(
        IEnumerable<Endpoint> endpoints,
        IAuditPolicy policy,
        IReadOnlyDictionary<Type, (string Module, string Entity)> entityTypes)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(entityTypes);
        return
        [
            .. from endpoint in endpoints
               where endpoint.Metadata.GetMetadata<AuditedMetadata>() is not { IsRead: true }
               let returned = endpoint.Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>()
                   .Where(metadata => metadata.StatusCode is >= 200 and < 300 && metadata.Type is not null)
                   .SelectMany(metadata => Flatten(metadata.Type!, []))
               where returned.Any(type => entityTypes.TryGetValue(type, out var entity)
                   && policy.GetLevel(entity.Module, entity.Entity) == AuditLevel.Reads)
               select endpoint.DisplayName ?? endpoint.ToString() ?? "(endpoint)",
        ];
    }

    // The type itself and every type argument, element or public property type, however deep:
    // Page<Statement>, Statement[], IReadOnlyList<Statement>, class StatementPage { List<Statement> Items }.
    private static IEnumerable<Type> Flatten(Type type, HashSet<Type> visited)
    {
        if (!visited.Add(type))
            yield break;

        yield return type;
        var inner = type.IsArray
            ? [type.GetElementType()!]
            : type.GenericTypeArguments;
        var members = type.Namespace?.StartsWith("System", StringComparison.Ordinal) == true
            ? []
            : type.GetProperties().Where(property => property.GetIndexParameters().Length == 0)
                .Select(property => property.PropertyType);
        foreach (var next in inner.Concat(members).SelectMany(member => Flatten(member, visited)))
            yield return next;
    }
}
