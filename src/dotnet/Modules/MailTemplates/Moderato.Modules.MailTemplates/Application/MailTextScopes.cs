using Microsoft.Extensions.DependencyInjection;
using Moderato.Modules.MailTemplates.Domain;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Modules.MailTemplates.Application;

// Whose texts a request is about: those of the platform, or of the tenant of the request.
internal sealed record MailTextScope(Guid? TenantId)
{
    public MailTextEditors Editor => TenantId is null ? MailTextEditors.PlatformAdmin : MailTextEditors.TenantAdmin;
}

internal sealed class MailTextScopes(
    IServiceProvider services
)
{
    public static MailTextScope Platform { get; } = new(TenantId: null);

    public MailTextScope Tenant => new(
        services.GetRequiredService<ITenantContext>().TenantId?.Value
        ?? throw new InvalidOperationException("The request has no tenant."));

    public static bool HasTenants(IServiceProvider services) =>
        services.GetRequiredService<IServiceProviderIsService>().IsService(typeof(TenantContextAccessor));
}
