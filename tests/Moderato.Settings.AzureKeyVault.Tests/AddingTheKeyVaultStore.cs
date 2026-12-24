using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Moderato.Settings.AzureKeyVault.Tests;

public sealed class AddingTheKeyVaultStore
{
    [Fact]
    public async Task Without_a_vault_the_host_does_not_start()
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => StartAsync(vaultUri: null));

        Assert.Contains("VaultUri", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_vault_comes_from_the_configuration() =>
        await StartAsync(FakeKeyVault.Uri.ToString());

    [Fact]
    public void Without_a_credential_it_says_how_to_add_one()
    {
        var builder = Builder(FakeKeyVault.Uri.ToString());
        using var services = builder.Services.BuildServiceProvider();

        var exception = Assert.Throws<InvalidOperationException>(() => services.GetRequiredService<ISecretStore>());

        Assert.Contains("TokenCredential", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_host_has_one_secret_store() =>
        Assert.Throws<InvalidOperationException>(
            () => Builder(FakeKeyVault.Uri.ToString()).Services.AddAzureKeyVaultSecretStore());

    private static async Task StartAsync(string? vaultUri)
    {
        using var host = Builder(vaultUri).Build();
        await host.StartAsync(TestContext.Current.CancellationToken);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    private static HostApplicationBuilder Builder(string? vaultUri)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration[$"{AzureKeyVaultSecretStoreOptions.SectionName}:VaultUri"] = vaultUri;
        builder.Services.AddAzureKeyVaultSecretStore();
        return builder;
    }
}
