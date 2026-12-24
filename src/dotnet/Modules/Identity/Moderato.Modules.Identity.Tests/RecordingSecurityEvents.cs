using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Context;
using Moderato.MultiTenancy;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class RecordingSecurityEvents(
    IdentityDatabase database
) : IClassFixture<IdentityDatabase>
{
    private static readonly Guid Tenant = Guid.Parse("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_event_is_stored_for_the_audit_module_with_the_user_tenant_session_and_channel()
    {
        await using var services = Build();
        await using var scope = services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<ISecurityEventRecorder>().RecordAsync(
            new SecurityEvent(SecurityEventKeys.SignedIn)
            {
                AccountUserId = "user-1",
                UserId = "user-1",
                TenantId = Tenant,
                SessionId = "session-1",
                Channel = WorkChannels.Web,
                Parameters = new Dictionary<string, AuditValue> { ["scheme"] = "local" },
            },
            Token);

        var body = await scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Database
            .SqlQuery<byte[]>(
                $"SELECT Body AS [Value] FROM [identity].OutboxMessages WHERE Type = 'identity.audit-recorded.v1'")
            .SingleAsync(Token);
        var record = JsonSerializer.Deserialize<AuditRecordedIntegrationEvent>(body, JsonSerializerOptions.Web)!;
        Assert.Equal(
            ("identity", "security", "recorded", "audit.security.signed-in", "user", "user-1"),
            (record.Module, record.Category, record.Action, record.ScopeKey, record.EntityType, record.EntityId));
        Assert.Equal(
            ("user-1", Tenant, "session-1", "web"),
            (record.UserId, record.TenantId, record.SessionId, record.Channel));
    }

    private ServiceProvider Build()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddAuthentication();
        builder.Services.AddScoped<TenantContextAccessor>();
        builder.Services.AddScoped<Moderato.MultiTenancy.Abstractions.ITenantContext>(
            provider => provider.GetRequiredService<TenantContextAccessor>());
        builder.AddIdentityModule(identity => identity.UseSqlServer(database.Database.ConnectionString));
        return builder.Services.BuildServiceProvider();
    }
}
