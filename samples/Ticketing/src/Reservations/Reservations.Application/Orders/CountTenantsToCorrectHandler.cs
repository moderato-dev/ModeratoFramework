using Moderato.Contracts;
using Moderato.Results;
using Moderato.Settings.Abstractions;
using Reservations.Application.Contracts.Orders.Requests;
using Reservations.Application.Contracts.Orders.Responses;

namespace Reservations.Application.Orders;

public sealed record CountTenantsToCorrectQuery(
    ChangePlatformOrderSettingsRequest Planned
) : IQuery<Result<TenantsToCorrectResponse, ChangeSettingsError>>;

public sealed class CountTenantsToCorrectHandler(
    ISettingsWriter settings
) : IQueryHandler<CountTenantsToCorrectQuery, Result<TenantsToCorrectResponse, ChangeSettingsError>>
{
    public async Task<Result<TenantsToCorrectResponse, ChangeSettingsError>> HandleAsync(
        CountTenantsToCorrectQuery query,
        CancellationToken cancellationToken)
    {
        var tenants = await settings.CountTenantsToCorrectAsync<OrderSettings>(
            change => change.Apply(query.Planned),
            cancellationToken);
        return tenants.Map(count => new TenantsToCorrectResponse { Tenants = count });
    }
}
