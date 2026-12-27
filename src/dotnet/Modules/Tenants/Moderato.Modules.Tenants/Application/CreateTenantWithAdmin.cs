using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Tenants.Contracts.Requests;
using Moderato.Modules.Tenants.Contracts.Responses;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Application;

internal sealed class CreateTenantWithAdmin(
    ITenantCreator tenantCreator,
    IAuditScopeFactory audits
) : ICommandHandler<CreateTenantRequest, Result<TenantResponse, CreateTenantWithAdminError>>
{
    public async Task<Result<TenantResponse, CreateTenantWithAdminError>> HandleAsync(
        CreateTenantRequest command,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.tenants.created");

        var tenant = new NewTenant(command.Slug, command.Name);
        if (string.IsNullOrWhiteSpace(command.FirstAdminEmail))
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
                    return new FirstAdminNotSupportedError();

                var named = await admins.NameFirstAsync(command.FirstAdminEmail, token).ConfigureAwait(false);
                return named.MapError(error => (CreateTenantWithAdminError)error);
            },
            cancellationToken).ConfigureAwait(false);
    }
}
