using Banking.Application.Contracts.Customers;
using Moderato.Results;
using Moderato.Settings.Abstractions;

namespace Banking.Application.Customers;

// <snippet:set-secret-handler>
public sealed class SetSanctionsApiKeyHandler(
    ISettingsWriter settings
)
{
    public Task<Result<ChangeSettingsError>> HandleAsync(
        SetSanctionsApiKeyRequest request,
        CancellationToken cancellationToken) =>
        settings.ChangeAsync<SanctionsSettings>(
            SettingLayer.Tenant,
            change => change.SetSecret(s => s.ApiKey, request.ApiKey),   // sets or replaces it
            cancellationToken);
}
// </snippet:set-secret-handler>
