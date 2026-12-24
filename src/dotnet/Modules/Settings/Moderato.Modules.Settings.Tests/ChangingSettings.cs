using System.Text.Json;
using Moderato.Auditing.Primitives;
using Moderato.Modules.Settings.Infrastructure;
using Moderato.Modules.Settings.Tests.Fixtures;
using Moderato.Settings.Abstractions;
using Moderato.Testing.Integration;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Moderato.Modules.Settings.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ChangingSettings(
    SettingsDatabase database
) : IClassFixture<SettingsDatabase>,
    IAsyncLifetime
{
    private ShopApp _app = null!;

    public async ValueTask InitializeAsync()
    {
        await database.ExecuteAsync(
            "DELETE FROM settings.SettingValues; DELETE FROM settings.SettingLimits; DELETE FROM settings.OutboxMessages; "
            + "UPDATE settings.SettingsRevision SET Revision += 1;");
        _app = await ShopApp.StartAsync(database.ConnectionString);
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_migrated_schema_matches_the_model() =>
        await SchemaAssert.MatchesModelAsync<SettingsDbContext>(_app.Services);

    [Fact]
    public async Task The_platform_changes_the_default_of_every_tenant_and_a_tenant_overrides_it()
    {
        await _app.ChangeAsync(null, change => change.Set(s => s.MaxTickets, 8));
        await _app.ChangeAsync(ShopApp.Acme, change => change.Set(s => s.MaxTickets, 4));

        Assert.Equal((8, 4, 8), (_app.MaxTickets(), _app.MaxTickets(ShopApp.Acme), _app.MaxTickets(ShopApp.Globex)));
    }

    [Fact]
    public async Task A_reset_returns_to_the_layer_above()
    {
        await _app.ChangeAsync(null, change => change.Set(s => s.MaxTickets, 8));
        await _app.ChangeAsync(ShopApp.Acme, change => change.Set(s => s.MaxTickets, 4));

        await _app.ChangeAsync(ShopApp.Acme, change => change.Reset(s => s.MaxTickets));

        Assert.Equal(8, _app.MaxTickets(ShopApp.Acme));
    }

    [Fact]
    public async Task Another_instance_sees_the_change_at_its_next_refresh()
    {
        await using var other = await ShopApp.StartAsync(database.ConnectionString);
        await _app.ChangeAsync(ShopApp.Acme, change => change.Set(s => s.MaxTickets, 4));
        Assert.Equal(10, other.MaxTickets(ShopApp.Acme));

        other.Time.Advance(TimeSpan.FromSeconds(5));

        await Eventually(() => other.MaxTickets(ShopApp.Acme) == 4);
    }

    [Fact]
    public async Task A_new_instance_starts_with_the_stored_values()
    {
        await _app.ChangeAsync(null, change => change.Set(s => s.MaxTickets, 8));

        await using var other = await ShopApp.StartAsync(database.ConnectionString);

        Assert.Equal(8, other.MaxTickets());
    }

    [Fact]
    public async Task Changes_at_the_same_time_are_all_kept()
    {
        await Task.WhenAll(
            _app.ChangeAsync(null, change => change.Set(s => s.MaxTickets, 8)),
            _app.ChangeAsync(ShopApp.Acme, change => change.Set(s => s.MaxTickets, 4)),
            _app.ChangeAsync(ShopApp.Globex, change => change.Set(s => s.Greeting, "Hi")));

        Assert.Equal(
            (8, 4, "Hi"),
            (_app.MaxTickets(), _app.MaxTickets(ShopApp.Acme), _app.Read(ShopApp.Globex).Greeting));
    }

    [Fact]
    public async Task Every_change_is_audited_with_the_old_and_the_new_value()
    {
        await _app.ChangeAsync(ShopApp.Acme, change => change.Set(s => s.MaxTickets, 4));
        await _app.ChangeAsync(ShopApp.Acme, change => change.Set(s => s.MaxTickets, 6));
        await _app.ChangeAsync(ShopApp.Acme, change => change.Reset(s => s.MaxTickets));

        var records = await AuditRecordsAsync();
        Assert.Equal(
            [(AuditAction.Created, null, "4"), (AuditAction.Changed, "4", "6"), (AuditAction.Deleted, "6", null)],
            records.Select(record =>
            {
                var change = Assert.Single(record.Changes);
                return (record.Action, change.OldValue?.Value as string, change.NewValue?.Value as string);
            }));
        Assert.All(records, record => Assert.Equal(
            ("setting", "Tenant/Shop:Orders:MaxTickets", ShopApp.Acme.Value, "admin-1"),
            (record.EntityType, record.EntityId, record.TenantId, record.UserId)));
    }

    [Fact]
    public async Task A_value_the_module_refuses_is_not_stored()
    {
        var result = await _app.TryChangeAsync(ShopApp.Acme, change => change.Set(s => s.MaxTickets, 0));

        Assert.True(result.Error is SettingsErrors.Invalid { Reason: "MaxTickets must be positive." });
        Assert.Equal(10, _app.MaxTickets(ShopApp.Acme));
    }

    [Fact]
    public async Task A_stored_value_that_is_no_longer_valid_can_be_repaired()
    {
        await database.ExecuteAsync(
            "INSERT INTO settings.SettingValues VALUES ('Platform', '', 'Shop:Orders:MaxTickets', '0'); "
            + "UPDATE settings.SettingsRevision SET Revision += 1;");
        await using var app = await ShopApp.StartAsync(database.ConnectionString);

        await app.ChangeAsync(null, change => change.Set(s => s.MaxTickets, 3));

        Assert.Equal(3, app.MaxTickets());
    }

    [Fact]
    public async Task Stored_values_that_no_longer_fit_the_code_are_ignored()
    {
        await database.ExecuteAsync(
            "INSERT INTO settings.SettingValues VALUES ('Platform', '', 'Shop:Orders:Removed', '1'), "
            + "('Platform', '', 'Shop:Orders:MaxTickets', '\"many\"'); "
            + "UPDATE settings.SettingsRevision SET Revision += 1;");

        await using var app = await ShopApp.StartAsync(database.ConnectionString);

        Assert.Equal(10, app.MaxTickets());
    }

    [Fact]
    public async Task The_platform_limits_what_a_tenant_may_set()
    {
        await _app.ChangeAsync(null, change => change.Limit(s => s.MaxTickets, SettingLimit.Range(1, 6)));

        var refused = await _app.TryChangeAsync(ShopApp.Acme, change => change.Set(s => s.MaxTickets, 7));
        await _app.ChangeAsync(ShopApp.Acme, change => change.Set(s => s.MaxTickets, 5));

        Assert.True(refused.Error is SettingsErrors.OutsideLimit);
        Assert.Equal((5, 6), (_app.MaxTickets(ShopApp.Acme), _app.MaxTickets(ShopApp.Globex)));
    }

    [Fact]
    public async Task A_change_on_another_instance_is_checked_against_the_newest_limit()
    {
        await using var other = await ShopApp.StartAsync(database.ConnectionString);
        await _app.ChangeAsync(null, change => change.Lock(s => s.MaxTickets));

        var refused = await other.TryChangeAsync(ShopApp.Acme, change => change.Set(s => s.MaxTickets, 4));

        Assert.True(refused.Error is SettingsErrors.Locked { By: SettingLayer.Platform });
    }

    [Fact]
    public async Task A_limit_and_a_lock_are_audited()
    {
        await _app.ChangeAsync(null, change => change.Limit(s => s.MaxTickets, SettingLimit.Range(1, 6)));
        await _app.ChangeAsync(null, change => change.Lock(s => s.MaxTickets));

        var records = await AuditRecordsAsync();

        Assert.All(records, record => Assert.Equal(
            ("setting-limit", "Platform/Shop:Orders:MaxTickets", "admin-1"),
            (record.EntityType, record.EntityId, record.UserId)));
        Assert.Contains(
            records[0].Changes,
            change => change.NewValue?.Value as string == """{"minimum":1,"maximum":6}""");
        Assert.Equal(AuditAction.Changed, records[1].Action);
        Assert.Equal("isLocked", Assert.Single(records[1].Changes).Field);
    }

    [Fact]
    public async Task A_user_without_the_permission_of_the_layer_is_refused()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _app.TryChangeAsync(
            ShopApp.Acme,
            change => change.Set(s => s.MaxTickets, 4),
            ShopSettings.ManagePlatform));

        Assert.Equal(10, _app.MaxTickets(ShopApp.Acme));
    }

    [Fact]
    public async Task A_layer_changes_only_what_its_definition_allows() =>
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _app.TryChangeAsync(null, change => change.Set(s => s.Greeting, "Hi")));

    [Fact]
    public async Task The_layer_fits_the_scope()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _app.TryChangeAsync(
            ShopApp.Acme,
            change => change.Set(s => s.MaxTickets, 4),
            ShopSettings.ManagePlatform,
            SettingLayer.Platform));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _app.TryChangeAsync(
            null,
            change => change.Set(s => s.MaxTickets, 4),
            ShopSettings.ManageTenant,
            SettingLayer.Tenant));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _app.TryChangeAsync(
            ShopApp.Acme,
            change => change.Set(s => s.MaxTickets, 4),
            layer: SettingLayer.User));
    }

    private async Task<List<AuditRecord>> AuditRecordsAsync() =>
        (await database.Database.ReadOutboxAsync(
            SettingsModule.ModuleName,
            cancellationToken: TestContext.Current.CancellationToken))
        .Select(message => message.Body.Deserialize<AuditRecordedIntegrationEvent>(
            JsonSerializerOptions.Web)!.ToAuditRecord())
        .ToList();

    private static async Task Eventually(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 100 && !condition(); attempt++)
            await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.True(condition());
    }
}
