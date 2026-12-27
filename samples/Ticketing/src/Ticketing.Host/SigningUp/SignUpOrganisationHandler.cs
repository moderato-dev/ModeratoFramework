using Catalog.Application.Contracts.Halls;
using Catalog.Application.Contracts.SigningUp;
using Catalog.Application.Halls;
using Moderato.AspNetCore.Bff;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Results;

namespace Ticketing.Host.SigningUp;

public sealed class SignUpOrganisationHandler(
    ITenantCreator tenantCreator
)
{
    private static readonly ZoneLayout FirstZone = new()
    {
        Name = "Stalls",
        Rows = [new() { Label = "A", Seats = [.. Enumerable.Range(1, 10).Select(seat => $"A{seat}")] }],
    };

    public async Task<Result<SignUpResponse, SignUpError>> HandleAsync(
        SignUpRequest request,
        CancellationToken cancellationToken)
    {
        var organisation = await tenantCreator.CreateAsync<SignUpError>(
            new NewTenant(request.Slug, request.OrganisationName),
            toError: error => error,
            setUp: (services, token) => AddHallAndAdminAsync(services, request, token),
            cancellationToken);
        if (organisation.IsFailure)
            return organisation.Error;

        return new SignUpResponse
        {
            TenantId = organisation.Value.TenantId,
            SignInPath = $"{BffDefaults.LoginPath}?tenant={organisation.Value.TenantId}",
        };
    }

    // In the new tenant and its transaction: an error here leaves nothing behind.
    private static async Task<Result<SignUpError>> AddHallAndAdminAsync(
        IServiceProvider services,
        SignUpRequest request,
        CancellationToken cancellationToken)
    {
        var hall = await AddFirstHallAsync(services, request, cancellationToken);
        if (hall.IsFailure)
            return hall;

        return await NameFirstAdminAsync(services, request, cancellationToken);
    }

    private static async Task<Result<SignUpError>> AddFirstHallAsync(
        IServiceProvider services,
        SignUpRequest request,
        CancellationToken cancellationToken)
    {
        var hall = await services.GetRequiredService<CreateHallHandler>().HandleAsync(
            new CreateHallRequest { Name = request.HallName, Zones = [FirstZone] },
            cancellationToken);
        if (hall.IsFailure)
            return (SignUpError)hall.Error;

        return Result.Ok();
    }

    private static async Task<Result<SignUpError>> NameFirstAdminAsync(
        IServiceProvider services,
        SignUpRequest request,
        CancellationToken cancellationToken)
    {
        var named = await services.GetRequiredService<ITenantAdmins>().NameFirstAsync(
            request.AdminEmail,
            cancellationToken);
        return named.MapError(error => (SignUpError)error);
    }
}
