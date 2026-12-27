using Moderato.Contracts;
using Moderato.Settings.Abstractions;
using Reservations.Application.Contracts.Orders.Responses;

namespace Reservations.Application.Orders;

public sealed record GetOrderSettingsQuery : IQuery<OrderSettingsResponse>;

public sealed class GetOrderSettingsHandler(
    ISettingInspector settings
) : IQueryHandler<GetOrderSettingsQuery, OrderSettingsResponse>
{
    public Task<OrderSettingsResponse> HandleAsync(
        GetOrderSettingsQuery query,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(settings.Inspect((OrderSettings s) => s.MaxSeatsPerOrder).ToResponse());
    }
}
