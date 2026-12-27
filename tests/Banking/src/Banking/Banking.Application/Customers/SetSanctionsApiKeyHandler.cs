using Banking.Application.Contracts.Customers.Requests;
using Moderato.Contracts;
using Moderato.Results;
using Moderato.Settings.Abstractions;

namespace Banking.Application.Customers;

// <snippet:set-secret-handler>
public sealed class SetSanctionsApiKeyHandler(
    ISettingsWriter settings
) : ICommandHandler<SetSanctionsApiKeyRequest, Result<ChangeSettingsError>>
{
    public Task<Result<ChangeSettingsError>> HandleAsync(
        SetSanctionsApiKeyRequest command,
        CancellationToken cancellationToken) =>
        settings.ChangeAsync<SanctionsSettings>(
            SettingLayer.Tenant,
            change => change.SetSecret(s => s.ApiKey, command.ApiKey),   // sets or replaces it
            cancellationToken);
}
// </snippet:set-secret-handler>
