using Microsoft.Extensions.DependencyInjection;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Application;

internal sealed class CreateTenantWithAdmin(
    ITenantCreator tenantCreator
)
{
    public async Task<Result<TenantResponse, CreateTenantWithAdminError>> HandleAsync(
        CreateTenantRequest request,
        CancellationToken cancellationToken)
    {
        var tenant = new NewTenant(request.Slug, request.Name);
        if (string.IsNullOrWhiteSpace(request.FirstAdminEmail))
        {
            var created = await tenantCreator.CreateAsync(tenant, cancellationToken).ConfigureAwait(false);
            return created.MapError(error => (CreateTenantWithAdminError)error);
        }

        return await tenantCreator.CreateAsync<CreateTenantWithAdminError>(
            tenant,
            error => error,
            async (services, token) =>
            {
                if (services.GetService<ITenantAdmins>() is not { } admins)
                    return (CreateTenantWithAdminError)new FirstAdminNotSupportedError();

                var named = await admins.NameFirstAsync(request.FirstAdminEmail, token).ConfigureAwait(false);
                return named.MapError(error => (CreateTenantWithAdminError)error);
            },
            cancellationToken).ConfigureAwait(false);
    }
}
