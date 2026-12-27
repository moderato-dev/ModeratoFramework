using Catalog.Application.Contracts.Halls.Requests;
using Catalog.Application.Contracts.Halls;
using Catalog.Application.Contracts.SigningUp.Requests;
using Catalog.Application.Contracts.SigningUp.Responses;
using Catalog.Application.Halls;
using Moderato.AspNetCore.Bff;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Results;

namespace Ticketing.Host.SigningUp;

public sealed class SignUpOrganisationHandler(
    ITenantCreator tenantCreator,
    IAuditScopeFactory audits
) : ICommandHandler<SignUpRequest, Result<SignUpResponse, SignUpError>>
{
    private static readonly ZoneLayout FirstZone = new()
    {
        Name = "Stalls",
        Rows = [new() { Label = "A", Seats = [.. Enumerable.Range(1, 10).Select(seat => $"A{seat}")] }],
    };

    public async Task<Result<SignUpResponse, SignUpError>> HandleAsync(
        SignUpRequest command,
        CancellationToken cancellationToken)
    {
        // around everything: the hall and the admin nest under it
        using var audit = audits.Begin("audit.organisations.signed-up");

        var organisation = await tenantCreator.CreateAsync<SignUpError>(
            new NewTenant(command.Slug, command.OrganisationName),
            toError: error => error,
            setUp: (services, token) => AddHallAndAdminAsync(services, command, token),
            cancellationToken);
        if (organisation.IsFailure)
            return organisation.Failure;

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
            return hall.Failure;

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
