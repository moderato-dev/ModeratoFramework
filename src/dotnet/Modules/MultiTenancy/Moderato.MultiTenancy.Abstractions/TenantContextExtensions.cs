using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy.Abstractions;

/// <summary>Host scope versus tenant scope, made explicit.</summary>
public static class TenantContextExtensions
{
    extension(ITenantContext context)
    {
        /// <summary>Whether this scope has no tenant.</summary>
        public bool IsHostScope => context.TenantId is null;

        /// <summary>The tenant of this scope; an <see cref="InvalidOperationException"/> in host scope.</summary>
        public TenantId RequiredTenantId =>
            context.TenantId ?? throw new InvalidOperationException(
                "No tenant: this code runs in host scope, but needs a tenant scope. Resolve the tenant at the edge "
                + "(HTTP, message, job) first.");
    }
}
