using Moderato.Results;
using Moderato.Settings.Abstractions;
using Reservations.Application.Contracts.Orders;

namespace Reservations.Application.Orders;

public sealed class CountTenantsToCorrectHandler(
    ISettingsWriter settings
)
{
    public async Task<Result<TenantsToCorrectResponse, ChangeSettingsError>> HandleAsync(
        ChangePlatformOrderSettingsRequest planned,
        CancellationToken cancellationToken)
    {
        var tenants = await settings.CountTenantsToCorrectAsync<OrderSettings>(
            change => change.Apply(planned),
            cancellationToken);
        return tenants.Map(count => new TenantsToCorrectResponse { Tenants = count });
    }
}
