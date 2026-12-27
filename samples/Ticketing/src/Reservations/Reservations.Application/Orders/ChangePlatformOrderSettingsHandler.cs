using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;
using Moderato.Settings.Abstractions;
using Reservations.Application.Contracts.Orders.Requests;

namespace Reservations.Application.Orders;

public sealed class ChangePlatformOrderSettingsHandler(
    ISettingsWriter settings,
    IAuditScopeFactory audits
) : ICommandHandler<ChangePlatformOrderSettingsRequest, Result<ChangeSettingsError>>
{
    public async Task<Result<ChangeSettingsError>> HandleAsync(
        ChangePlatformOrderSettingsRequest command,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.order-settings.changed");

        return await settings.ChangeAsync<OrderSettings>(
            SettingLayer.Platform,
            change => change.Apply(command),
            cancellationToken);
    }
}
