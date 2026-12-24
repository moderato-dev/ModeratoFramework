using Moderato.Results;
using Moderato.Settings.Abstractions;
using Reservations.Application.Contracts.Orders;

namespace Reservations.Application.Orders;

public sealed class ChangePlatformOrderSettingsHandler(
    ISettingsWriter settings
)
{
    public Task<Result<ChangeSettingsError>> HandleAsync(
        ChangePlatformOrderSettingsRequest request,
        CancellationToken cancellationToken) =>
        settings.ChangeAsync<OrderSettings>(
            SettingLayer.Platform,
            change => change.Apply(request),
            cancellationToken);
}
