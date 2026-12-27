using Catalog.Application.Contracts.Halls;
using Catalog.Application.Contracts.SigningUp;
using Catalog.Application.Halls;
using Moderato.AspNetCore.Bff;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Results;

namespace Ticketing.Host.SigningUp;

public sealed class SignUpHandler(
    ITenantCreator tenants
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
        var created = await tenants.CreateAsync<SignUpError>(
            new NewTenant(request.Slug, request.OrganisationName),
            error => error,
            (services, token) => SetUpAsync(services, request, token),
            cancellationToken);
        if (created.IsFailure)
            return created.Error;

        return new SignUpResponse
        {
            TenantId = created.Value.TenantId,
            SignInPath = $"{BffDefaults.LoginPath}?tenant={created.Value.TenantId}",
        };
    }

    // In the new tenant and its transaction: an error here leaves nothing behind.
    private static async Task<Result<SignUpError>> SetUpAsync(
        IServiceProvider services,
        SignUpRequest request,
        CancellationToken cancellationToken)
    {
        var hall = await services.GetRequiredService<CreateHallHandler>().HandleAsync(
            new CreateHallRequest { Name = request.HallName, Zones = [FirstZone] },
            cancellationToken);
        if (hall.IsFailure)
            return (SignUpError)hall.Error;

        var named = await services.GetRequiredService<ITenantAdmins>().NameFirstAsync(
            request.AdminEmail,
            cancellationToken);
        return named.MapError(error => (SignUpError)error);
    }
}
