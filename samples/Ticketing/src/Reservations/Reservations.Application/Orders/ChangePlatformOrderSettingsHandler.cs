using Moderato.Contracts;
using Moderato.Results;
using Moderato.Settings.Abstractions;
using Reservations.Application.Contracts.Orders.Requests;

namespace Reservations.Application.Orders;

public sealed class ChangePlatformOrderSettingsHandler(
    ISettingsWriter settings
) : ICommandHandler<ChangePlatformOrderSettingsRequest, Result<ChangeSettingsError>>
{
    public Task<Result<ChangeSettingsError>> HandleAsync(
        ChangePlatformOrderSettingsRequest command,
        CancellationToken cancellationToken) =>
        settings.ChangeAsync<OrderSettings>(
            SettingLayer.Platform,
            change => change.Apply(command),
            cancellationToken);
}
