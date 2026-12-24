using Moderato.Settings.Abstractions;
using Reservations.Application.Contracts.Orders;

namespace Reservations.Application.Orders;

public sealed class GetOrderSettingsHandler(
    ISettingInspector settings
)
{
    public Task<OrderSettingsResponse> HandleAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(settings.Inspect((OrderSettings s) => s.MaxSeatsPerOrder).ToResponse());
    }
}
