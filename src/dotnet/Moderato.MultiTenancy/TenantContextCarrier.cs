using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy;

/// <summary>Carries the tenant of the scope in <see cref="ContextHeaders.TenantId"/>; no header = host scope.</summary>
internal sealed class TenantContextCarrier(
    ITenantContext tenantContext
) : IContextCarrier
{
    public void Capture(IDictionary<string, string> headers)
    {
        if (tenantContext.TenantId is { } tenantId)
        {
            headers[ContextHeaders.TenantId] = tenantId.Value;
        }
    }

    public IDisposable Restore(IReadOnlyDictionary<string, string> headers, IServiceProvider scope)
    {
        if (headers.TryGetValue(ContextHeaders.TenantId, out var value))
        {
            scope.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(value, null));
        }

        return NoUndo.Instance;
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
