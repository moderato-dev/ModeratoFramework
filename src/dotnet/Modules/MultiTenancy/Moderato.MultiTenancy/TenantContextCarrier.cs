using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moderato.Context;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy;

internal sealed class TenantContextCarrier(
    ITenantContext tenantContext
) : IContextCarrier
{
    public void Capture(IDictionary<string, string> headers)
    {
        if (tenantContext.TenantId is { } tenantId)
        {
            headers[ContextHeaders.TenantId] = tenantId.ToString();
        }
    }

    public IDisposable Restore(IReadOnlyDictionary<string, string> headers, IServiceProvider scope)
    {
        if (!headers.TryGetValue(ContextHeaders.TenantId, out var value))
            return NoUndo.Instance;

        var accessor = scope.GetRequiredService<TenantContextAccessor>();
        accessor.Set(TenantId.Parse(value, null));
        if (scope.GetService<ITenantCatalog>() is { } catalog)
            accessor.LookUpSlug(catalog);

        var logScope = scope.GetService<ILogger<TenantContextAccessor>>() is { } logger
            ? accessor.BeginLogScope(logger)
            : null;
        return logScope ?? NoUndo.Instance;
    }

    // The tenant ends with its DI scope: nothing to undo.
    private sealed class NoUndo : IDisposable
    {
        public static readonly NoUndo Instance = new();

        public void Dispose()
        {
        }
    }
}
