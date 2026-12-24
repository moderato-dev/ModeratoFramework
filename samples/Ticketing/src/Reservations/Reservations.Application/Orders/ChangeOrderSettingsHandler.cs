using Moderato.Results;
using Moderato.Settings.Abstractions;
using Reservations.Application.Contracts.Orders;

namespace Reservations.Application.Orders;

public sealed class ChangeOrderSettingsHandler(
    ISettingsWriter settings
)
{
    public Task<Result<ChangeSettingsError>> HandleAsync(
        ChangeOrderSettingsRequest request,
        CancellationToken cancellationToken) =>
        settings.ChangeAsync<OrderSettings>(
            SettingLayer.Tenant,
            change =>
            {
                if (request.MaxSeatsPerOrder is { } maximum)
                    change.Set(s => s.MaxSeatsPerOrder, maximum);
                else
                    change.Reset(s => s.MaxSeatsPerOrder);
            },
            cancellationToken);
}
