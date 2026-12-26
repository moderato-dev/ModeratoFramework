using Microsoft.Extensions.DependencyInjection;
using Moderato.Modules.NotificationTemplates.Domain;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Modules.NotificationTemplates.Application;

// Whose texts a request is about: those of the platform, or of the tenant of the request.
internal sealed record TemplateTextScope(Guid? TenantId)
{
    public TemplateTextEditors Editor =>
        TenantId is null ? TemplateTextEditors.PlatformAdmin : TemplateTextEditors.TenantAdmin;
}

internal sealed class TemplateTextScopes(
    IServiceProvider services
)
{
    public static TemplateTextScope Platform { get; } = new(TenantId: null);

    public TemplateTextScope Tenant => new(
        services.GetRequiredService<ITenantContext>().TenantId?.Value
        ?? throw new InvalidOperationException("The request has no tenant."));

    public static bool HasTenants(IServiceProvider services) =>
        services.GetRequiredService<IServiceProviderIsService>().IsService(typeof(TenantContextAccessor));
}
