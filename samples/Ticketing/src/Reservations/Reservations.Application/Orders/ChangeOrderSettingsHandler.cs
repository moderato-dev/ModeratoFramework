using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;
using Moderato.Settings.Abstractions;
using Reservations.Application.Contracts.Orders.Requests;

namespace Reservations.Application.Orders;

public sealed class ChangeOrderSettingsHandler(
    ISettingsWriter settings,
    IAuditScopeFactory audits
) : ICommandHandler<ChangeOrderSettingsRequest, Result<ChangeSettingsError>>
{
    public async Task<Result<ChangeSettingsError>> HandleAsync(
        ChangeOrderSettingsRequest command,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.order-settings.changed");

        return await settings.ChangeAsync<OrderSettings>(
            SettingLayer.Tenant,
            change =>
            {
                if (command.MaxSeatsPerOrder is { } maximum)
                    change.Set(s => s.MaxSeatsPerOrder, maximum);
                else
                    change.Reset(s => s.MaxSeatsPerOrder);
            },
            cancellationToken);
    }
}
