using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modules.Audit.Application;

namespace Moderato.Modules.Audit.Api;

internal static class AuditRightsOfCaller
{
    public static AuditRights AuditRights(this HttpContext context, IReadOnlyList<string> modules)
    {
        var claimType = context.RequestServices.GetRequiredService<IOptions<PermissionOptions>>().Value.ClaimType;
        var granted = context.User.FindAll(claimType).Select(claim => claim.Value).ToHashSet(StringComparer.Ordinal);
        return Application.AuditRights.Of(granted, modules);
    }
}
