using Microsoft.Extensions.Options;
using Reservations.Application.Contracts.Orders;

namespace Reservations.Application.Orders;

public sealed class GetOrderSettingsHandler(
    IOptionsSnapshot<OrderSettings> settings
)
{
    public Task<OrderSettingsResponse> HandleAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(settings.Value.ToResponse());
    }
}
