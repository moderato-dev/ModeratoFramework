using Banking.Application.Contracts.Accounts.Requests;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;
using Moderato.Settings.Abstractions;

namespace Banking.Application.Accounts;

// <snippet:change-settings-handler>
public sealed record ChangeAccountLimitsCommand(SettingLayer Layer, ChangeAccountLimitsRequest Request);

public sealed class ChangeAccountLimitsHandler(
    ISettingsWriter settings,
    IAuditScopeFactory audits
) : ICommandHandler<ChangeAccountLimitsCommand, Result<ChangeSettingsError>>
{
    public async Task<Result<ChangeSettingsError>> HandleAsync(
        ChangeAccountLimitsCommand command,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.account-limits.changed");

        return await settings.ChangeAsync<AccountLimitSettings>(
            command.Layer,
            change =>
            {
                if (command.Request.MaxAccountsPerCustomer is { } maximum)
                    change.Set(s => s.MaxAccountsPerCustomer, maximum);
                else
                    change.Reset(s => s.MaxAccountsPerCustomer); // follow the layer below again
            },
            cancellationToken);
    }
}
// </snippet:change-settings-handler>
