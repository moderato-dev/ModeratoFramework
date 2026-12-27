using Banking.Application.Contracts.Customers.Requests;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;
using Moderato.Settings.Abstractions;

namespace Banking.Application.Customers;

// <snippet:set-secret-handler>
public sealed class SetSanctionsApiKeyHandler(
    ISettingsWriter settings,
    IAuditScopeFactory audits
) : ICommandHandler<SetSanctionsApiKeyRequest, Result<ChangeSettingsError>>
{
    public async Task<Result<ChangeSettingsError>> HandleAsync(
        SetSanctionsApiKeyRequest command,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.sanctions.api-key-set");

        return await settings.ChangeAsync<SanctionsSettings>(
            SettingLayer.Tenant,
            change => change.SetSecret(s => s.ApiKey, command.ApiKey),   // sets or replaces it
            cancellationToken);
    }
}
// </snippet:set-secret-handler>
