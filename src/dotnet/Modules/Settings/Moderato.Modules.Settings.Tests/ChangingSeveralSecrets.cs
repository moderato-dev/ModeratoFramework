using Moderato.Modules.Settings.Tests.Fixtures;
using Moderato.Settings.Abstractions;

namespace Moderato.Modules.Settings.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ChangingSeveralSecrets(
    SettingsDatabase database
) : IClassFixture<SettingsDatabase>,
    IAsyncLifetime
{
    private readonly UnreliableSecretStore _store = new();
    private ShopApp _app = null!;

    public async ValueTask InitializeAsync()
    {
        await database.ExecuteAsync(
            "DELETE FROM settings.SettingValues; DELETE FROM settings.OutboxMessages; "
            + "UPDATE settings.SettingsRevision SET Revision += 1;");
        _app = await ShopApp.StartAsync(database.ConnectionString, _store);
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task When_the_second_write_fails_a_replaced_first_secret_is_restored(bool isCancelled)
    {
        await _app.ChangeAsync(
            ShopApp.Acme,
            change => change.SetSecret(s => s.ApiKey, "old key").SetSecret(s => s.SigningKey, "old signing key"));

        await AssertNothingChangesAsync(
            change => change.SetSecret(s => s.ApiKey, "new key").SetSecret(s => s.SigningKey, "new signing key"),
            isCancelled);
    }

    [Fact]
    public async Task When_the_second_write_fails_a_removed_first_secret_is_restored()
    {
        await _app.ChangeAsync(ShopApp.Acme, change => change.SetSecret(s => s.ApiKey, "old key"));

        await AssertNothingChangesAsync(
            change => change.Reset(s => s.ApiKey).SetSecret(s => s.SigningKey, "new signing key"));
    }

    [Fact]
    public async Task When_the_second_write_fails_a_new_first_secret_is_removed() =>
        await AssertNothingChangesAsync(
            change => change.SetSecret(s => s.ApiKey, "new key").SetSecret(s => s.SigningKey, "new signing key"));

    [Fact]
    public async Task A_secret_that_cannot_be_read_any_more_can_be_set_again()
    {
        await _app.ChangeAsync(ShopApp.Acme, change => change.SetSecret(s => s.ApiKey, "lost key"));
        _store.IsUnreadable = true;

        await _app.ChangeAsync(ShopApp.Acme, change => change.SetSecret(s => s.ApiKey, "new key"));

        _store.IsUnreadable = false;
        Assert.Equal("new key", (await StoredAsync()).ApiKey);
    }

    private async Task AssertNothingChangesAsync(Action<SettingChanges<ShopSettings>> change, bool isCancelled = false)
    {
        var before = await StoredAsync();
        using var cancellation = new CancellationTokenSource();
        _store.AfterWrite = name =>
        {
            if (!name.EndsWith(nameof(ShopSettings.SigningKey), StringComparison.Ordinal))
                return;

            _store.AfterWrite = null;
            if (!isCancelled)
                throw new InvalidOperationException("The store is throttled.");

            cancellation.Cancel();
            cancellation.Token.ThrowIfCancellationRequested();
        };

        await Assert.ThrowsAnyAsync<Exception>(
            () => _app.TryChangeAsync(ShopApp.Acme, change, cancellationToken: cancellation.Token));

        Assert.Null(_store.AfterWrite);
        Assert.Equal(before, await StoredAsync());
    }

    private async Task<Stored> StoredAsync()
    {
        var rows = await database.ReadAsync("SELECT Value FROM settings.SettingValues ORDER BY [Key]");
        var messages = await database.ReadAsync("SELECT CAST(COUNT(*) AS nvarchar(10)) FROM settings.OutboxMessages");
        return new Stored(
            string.Join('|', rows),
            messages.Single(),
            await FindAsync(nameof(ShopSettings.ApiKey)),
            await FindAsync(nameof(ShopSettings.SigningKey)));
    }

    private Task<string?> FindAsync(string setting) => _store.FindAsync(
        $"Tenant/{ShopApp.Acme.Value}/{ShopSettings.Section}:{setting}",
        TestContext.Current.CancellationToken);

    private sealed record Stored(
        string Rows,
        string AuditRecords,
        string? ApiKey,
        string? SigningKey
    );
}
