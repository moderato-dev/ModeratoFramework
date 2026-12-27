using Moderato.Contracts;
using Moderato.Settings.Abstractions;
using Reservations.Application.Contracts.Orders.Responses;

namespace Reservations.Application.Orders;

public sealed record GetPlatformOrderSettingsQuery : IQuery<PlatformOrderSettingsResponse>;

public sealed class GetPlatformOrderSettingsHandler(
    ISettingInspector settings
) : IQueryHandler<GetPlatformOrderSettingsQuery, PlatformOrderSettingsResponse>
{
    public Task<PlatformOrderSettingsResponse> HandleAsync(
        GetPlatformOrderSettingsQuery query,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(settings.Inspect((OrderSettings s) => s.MaxSeatsPerOrder).ToPlatformResponse());
    }
}
