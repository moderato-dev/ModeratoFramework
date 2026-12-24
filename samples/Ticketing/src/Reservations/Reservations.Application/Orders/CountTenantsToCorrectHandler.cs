using Moderato.Results;
using Moderato.Settings.Abstractions;
using Reservations.Application.Contracts.Orders;

namespace Reservations.Application.Orders;

public sealed class CountTenantsToCorrectHandler(
    ISettingsWriter settings
)
{
    public async Task<Result<TenantsToCorrectResponse, ChangeSettingsError>> HandleAsync(
        int highestMaxSeatsPerOrder,
        CancellationToken cancellationToken)
    {
        var tenants = await settings.CountTenantsToCorrectAsync<OrderSettings>(
            change => change.Limit(s => s.MaxSeatsPerOrder, SettingLimit.AtMost(highestMaxSeatsPerOrder)),
            cancellationToken);
        return tenants.Map(count => new TenantsToCorrectResponse { Tenants = count });
    }
}
