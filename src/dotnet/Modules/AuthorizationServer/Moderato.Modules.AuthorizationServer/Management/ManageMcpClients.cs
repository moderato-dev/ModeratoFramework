using Moderato.Auditing.Abstractions;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using Moderato.Results;
using Moderato.Settings.Abstractions;

namespace Moderato.Modules.AuthorizationServer.Management;

[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class ManageMcpClients(
    ISettingInspector inspector,
    ISettingsWriter writer,
    IAuditScopeFactory audits
)
{
    public McpClientSettingsResponse Read()
    {
        var policy = inspector.Inspect((McpClientSettings s) => s.Policy);
        var verified = inspector.Inspect((McpClientSettings s) => s.VerifiedClients);
        var named = inspector.Inspect((McpClientSettings s) => s.NamedClients);
        return new McpClientSettingsResponse
        {
            Policy = policy.Value!.Value,
            PolicyOrigin = policy.ToOrigin(),
            VerifiedClients = verified.Value,
            VerifiedClientsOrigin = verified.ToOrigin(),
            NamedClients = named.Value,
            NamedClientsOrigin = named.ToOrigin(),
        };
    }

    public async Task<Result<ChangeSettingsError>> ChangeAsync(
        ManagedReach reach,
        ChangeMcpClientSettingsRequest request,
        CancellationToken ct)
    {
        using var audit = audits.Begin("audit.authorization-server.mcp-clients-changed");

        return await writer.ChangeAsync<McpClientSettings>(
            AdminScopes.SettingsOf(reach),
            change =>
            {
                SetOrReset(change, s => s.Policy, request.Policy);
                SetOrReset(change, s => s.VerifiedClients, request.VerifiedClients);
                SetOrReset(change, s => s.NamedClients, request.NamedClients);
            },
            ct);
    }

    private static void SetOrReset<TValue>(
        SettingChanges<McpClientSettings> change,
        Expression<Func<McpClientSettings, TValue>> setting,
        TValue? value)
    {
        if (value is null)
            change.Reset(setting);
        else
            change.Set(setting, value);
    }
}
