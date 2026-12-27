using Moderato.Modules.Identity.Infrastructure.Database;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.AspNetCore.Identity;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Context;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;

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

        var record = Assert.Single(await RecordsAsync(services, "user-1"));
        Assert.Equal(
            ("identity", "security", "recorded", "audit.security.signed-in", "user", "user-1"),
            (record.Module, record.Category, record.Action, record.ScopeKey, record.EntityType, record.EntityId));
        Assert.Equal(
            ("user-1", Tenant, "session-1", "web"),
            (record.UserId, record.TenantId, record.SessionId, record.Channel));
    }

    [Fact]
    public async Task An_event_of_a_tenant_does_not_wait_with_the_messages_of_that_tenant_while_it_is_suspended()
    {
        await using var services = Build();
        await using var scope = services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<ISecurityEventRecorder>().RecordAsync(
            new SecurityEvent(SecurityEventKeys.TenantSuspended) { TenantId = Tenant },
            Token);

        var headers = await scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Database
            .SqlQuery<string>(
                $"""
                SELECT Headers AS [Value] FROM [identity].OutboxMessages
                WHERE CAST(Body AS varchar(max)) LIKE '%tenant-suspended%'
                """)
            .ToListAsync(Token);
        Assert.DoesNotContain(ContextHeaders.TenantId, Assert.Single(headers), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Roles_changed_in_the_store_are_recorded_once_with_the_tenant_and_who_did_it()
    {
        await using var services = Build();
        var user = await CreateUserAsync(services, "teller");
        var before = (await RecordsAsync(services, user.ToString())).Count;

        await using (var scope = services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set("admin-1");
            scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.From(Tenant));
            await scope.ServiceProvider.GetRequiredService<IAppUserStore>().SetRolesAsync(
                user,
                ["approver", "auditor"],
                Token);
        }

        var record = Assert.Single((await RecordsAsync(services, user.ToString())).Skip(before));
        Assert.Equal(
            ("security", SecurityEventKeys.RolesChanged, "user", "admin-1", Tenant),
            (record.Category, record.ScopeKey, record.EntityType, record.UserId, record.TenantId));
        Assert.Equal(("approver, auditor", "teller"), Roles(record));
    }

    [Fact]
    public async Task The_first_roles_of_a_new_user_are_recorded_as_added()
    {
        await using var services = Build();

        var user = await CreateUserAsync(services, "teller");

        Assert.Equal(("teller", ""), Roles(Assert.Single(await RecordsAsync(services, user.ToString()))));
    }

    [Fact]
    public async Task Parallel_changes_to_the_same_roles_are_recorded_once()
    {
        await using var services = Build();
        var user = await CreateUserAsync(services);

        await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            await using var scope = services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IAppUserStore>().SetRolesAsync(user, ["teller"], Token);
        }));

        Assert.Equal(("teller", ""), Roles(Assert.Single(await RecordsAsync(services, user.ToString()))));
    }

    private static async Task<AppUserId> CreateUserAsync(ServiceProvider services, params string[] roles)
    {
        await using var scope = services.CreateAsyncScope();
        var user = new AppUser(AppUserId.New(new FakeTimeProvider()), "User") { Roles = roles };
        Assert.True(await scope.ServiceProvider.GetRequiredService<IAppUserStore>().CreateAsync(
            user,
            new UserLoginInfo("test", user.Id.ToString(), null),
            Token));
        return user.Id;
    }

    private static async Task<List<AuditRecordedIntegrationEvent>> RecordsAsync(
        ServiceProvider services,
        string account)
    {
        await using var scope = services.CreateAsyncScope();
        var bodies = await scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Database
            .SqlQuery<byte[]>(
                $"SELECT Body AS [Value] FROM [identity].OutboxMessages WHERE Type = 'identity.audit-recorded.v1'")
            .ToListAsync(Token);
        return
        [
            .. bodies.Select(
                    body => JsonSerializer.Deserialize<AuditRecordedIntegrationEvent>(body, JsonSerializerOptions.Web)!)
                .Where(record => record.EntityId == account)
                .OrderBy(record => record.OccurredAt),
        ];
    }

    private static (string? Added, string? Removed) Roles(AuditRecordedIntegrationEvent record) =>
        (record.ScopeParameters["added"].Value, record.ScopeParameters["removed"].Value);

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
