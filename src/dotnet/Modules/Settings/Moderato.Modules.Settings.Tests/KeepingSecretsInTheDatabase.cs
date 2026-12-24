using Microsoft.Extensions.DependencyInjection;
using Moderato.Modules.Settings.Tests.Fixtures;
using Moderato.Settings;
using Moderato.Settings.Tests;

namespace Moderato.Modules.Settings.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class KeepingSecretsInTheDatabase(
    SettingsDatabase database
) : SecretStoreTests,
    IClassFixture<SettingsDatabase>,
    IAsyncLifetime
{
    private const string Name = "Platform/Shop:Orders:ApiKey";

    private ShopApp _app = null!;

    protected override ISecretStore Store => _app.Services.GetRequiredService<ISecretStore>();

    public async ValueTask InitializeAsync() => _app = await ShopApp.StartAsync(database.ConnectionString);

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_database_holds_no_readable_value()
    {
        await Store.SetAsync(Name, "hunter2", TestContext.Current.CancellationToken);

        var stored = await database.ReadAsync(
            $"SELECT ProtectedValue FROM settings.SettingSecrets WHERE Name = '{Name}'");
        Assert.DoesNotContain("hunter2", Assert.Single(stored), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_value_copied_to_another_tenant_does_not_decrypt()
    {
        await Store.SetAsync(Name, "hunter2", TestContext.Current.CancellationToken);
        await database.ExecuteAsync(
            "INSERT INTO settings.SettingSecrets SELECT 'Tenant/other/Shop:Orders:ApiKey', ProtectedValue "
            + $"FROM settings.SettingSecrets WHERE Name = '{Name}'");

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => Store.FindAsync(
            "Tenant/other/Shop:Orders:ApiKey",
            TestContext.Current.CancellationToken));

        Assert.Contains("cannot be decrypted", exception.Message, StringComparison.Ordinal);
    }
}
