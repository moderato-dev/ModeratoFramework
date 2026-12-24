using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Modules.Settings.Tests.Fixtures;
using Moderato.MultiTenancy.Primitives;
using Moderato.Settings.Abstractions;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Settings.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ChangingSecrets(
    SettingsDatabase database
) : IClassFixture<SettingsDatabase>,
    IAsyncLifetime
{
    private ShopApp _app = null!;

    public async ValueTask InitializeAsync()
    {
        await database.ExecuteAsync(
            "DELETE FROM settings.SettingValues; DELETE FROM settings.SettingSecrets; "
            + "DELETE FROM settings.SettingLimits; "
            + "DELETE FROM settings.OutboxMessages; UPDATE settings.SettingsRevision SET Revision += 1;");
        _app = await ShopApp.StartAsync(database.ConnectionString);
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task A_tenant_sets_replaces_and_removes_its_own_secret()
    {
        await SetAsync(null, "of the platform");
        await SetAsync(ShopApp.Acme, "old");
        Assert.Equal("old", await ReadAsync(ShopApp.Acme));

        await SetAsync(ShopApp.Acme, "new");
        Assert.Equal(("new", "of the platform"), (await ReadAsync(ShopApp.Acme), await ReadAsync(ShopApp.Globex)));

        await _app.ChangeAsync(ShopApp.Acme, change => change.Reset(s => s.ApiKey));
        Assert.Equal("of the platform", await ReadAsync(ShopApp.Acme));
        Assert.Equal(
            ["Platform/Shop:Orders:ApiKey"],
            await database.ReadAsync("SELECT Name FROM settings.SettingSecrets"));
    }

    [Fact]
    public async Task A_tenant_uses_the_platforms_secret_while_that_is_locked()
    {
        await SetAsync(null, "of the platform");
        await SetAsync(ShopApp.Acme, "of acme");

        await _app.ChangeAsync(null, change => change.Lock(s => s.ApiKey));
        var refused = await _app.TryChangeAsync(ShopApp.Acme, change => change.SetSecret(s => s.ApiKey, "new"));

        Assert.True(refused.IsFailure);
        Assert.Equal("of the platform", await ReadAsync(ShopApp.Acme));

        await _app.ChangeAsync(null, change => change.Unlock(s => s.ApiKey));
        Assert.Equal("of acme", await ReadAsync(ShopApp.Acme));
    }

    [Fact]
    public async Task Another_instance_reads_the_new_secret()
    {
        await SetAsync(ShopApp.Acme, "old");
        await using var other = await ShopApp.StartAsync(database.ConnectionString);

        await SetAsync(ShopApp.Acme, "new");

        Assert.Equal("new", await ReadAsync(ShopApp.Acme, other));
    }

    [Fact]
    public async Task A_secret_is_never_logged_nor_stored_readable_and_every_change_is_audited()
    {
        const string first = "first-secret-value";
        const string second = "second-secret-value";
        await SetAsync(ShopApp.Acme, first);
        await SetAsync(ShopApp.Acme, second);
        await ReadAsync(ShopApp.Acme);
        var refused = await _app.TryChangeAsync(
            ShopApp.Acme,
            change => change.SetSecret(s => s.ApiKey, first).Set(s => s.MaxTickets, 0));
        Assert.True(refused.IsFailure);

        var audit = (await database.Database.ReadOutboxAsync(
                SettingsModule.ModuleName,
                cancellationToken: TestContext.Current.CancellationToken))
            .Select(message => message.Body.GetRawText())
            .ToList();
        var stored = await database.ReadAsync(
            "SELECT Value FROM settings.SettingValues UNION ALL SELECT ProtectedValue FROM settings.SettingSecrets");
        Assert.Equal(2, audit.Count);
        Assert.NotEmpty(_app.Logs);
        Assert.All(
            [.. audit, .. stored, .. _app.Logs, JsonSerializer.Serialize(_app.Read(ShopApp.Acme))],
            text =>
            {
                Assert.DoesNotContain(first, text, StringComparison.Ordinal);
                Assert.DoesNotContain(second, text, StringComparison.Ordinal);
            });
    }

    [Fact]
    public async Task When_the_store_fails_nothing_is_changed()
    {
        await SetAsync(ShopApp.Acme, "old");
        var before = _app.Read(ShopApp.Acme).ApiKey;
        await database.ExecuteAsync("EXEC sp_rename 'settings.SettingSecrets', 'Hidden'");
        try
        {
            await Assert.ThrowsAnyAsync<Exception>(() => _app.TryChangeAsync(
                ShopApp.Acme,
                change => change.SetSecret(s => s.ApiKey, "new").Set(s => s.MaxTickets, 4)));
        }
        finally
        {
            await database.ExecuteAsync("EXEC sp_rename 'settings.Hidden', 'SettingSecrets'");
        }

        await using var other = await ShopApp.StartAsync(database.ConnectionString);
        Assert.Equal((before, 10), (other.Read(ShopApp.Acme).ApiKey, other.MaxTickets(ShopApp.Acme)));
        Assert.Equal("old", await ReadAsync(ShopApp.Acme, other));
    }

    private Task SetAsync(TenantId? tenantId, string value) =>
        _app.ChangeAsync(tenantId, change => change.SetSecret(s => s.ApiKey, value));

    private async Task<string> ReadAsync(TenantId tenantId, ShopApp? app = null)
    {
        app ??= _app;
        return await app.Services.GetRequiredService<ISecretReader>().ReadAsync(
            app.Read(tenantId).ApiKey!,
            TestContext.Current.CancellationToken);
    }
}
