using Microsoft.AspNetCore.Http;

namespace Moderato.AspNetCore.MultiTenancy.Tests;

/// <summary>A project strategy: the tenant from a header (a real one also checks the user's membership).</summary>
public sealed class HeaderTenantResolver : ITenantResolver
{
    public ValueTask<string?> ResolveAsync(HttpContext context, CancellationToken cancellationToken) =>
        ValueTask.FromResult<string?>(context.Request.Headers["X-Tenant"].FirstOrDefault());
}
