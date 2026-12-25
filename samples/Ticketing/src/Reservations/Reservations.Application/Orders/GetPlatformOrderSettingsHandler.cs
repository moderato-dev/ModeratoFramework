using Moderato.Settings.Abstractions;
using Reservations.Application.Contracts.Orders;

namespace Reservations.Application.Orders;

public sealed class GetPlatformOrderSettingsHandler(
    ISettingInspector settings
)
{
    public Task<PlatformOrderSettingsResponse> HandleAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(settings.Inspect((OrderSettings s) => s.MaxSeatsPerOrder).ToPlatformResponse());
    }
}
