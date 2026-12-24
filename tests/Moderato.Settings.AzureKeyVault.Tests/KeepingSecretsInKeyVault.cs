using Moderato.Settings.Tests;

namespace Moderato.Settings.AzureKeyVault.Tests;

public sealed class KeepingSecretsInKeyVault : SecretStoreTests, IDisposable
{
    private const string Name = "Tenant/01980000-0000-7000-8000-00000000000a/Shop:Mail:Password";

    private readonly FakeKeyVault _vault = new();

    protected override ISecretStore Store =>
        new AzureKeyVaultSecretStore(_vault.CreateClient(), "setting", new InstantTime());

    public void Dispose() => _vault.Dispose();

    [Fact]
    public async Task The_name_in_the_vault_is_allowed_there_and_a_tag_tells_the_setting()
    {
        await Store.SetAsync(Name, "hunter2", TestContext.Current.CancellationToken);

        var (name, secret) = Assert.Single(_vault.Secrets);
        Assert.Matches("^setting-[0-9a-f]{64}$", name);
        Assert.Equal(Name, (string?)secret["tags"]!["moderato-setting"]);
    }

    [Fact]
    public async Task A_secret_that_is_still_being_deleted_can_be_set_again()
    {
        await Store.SetAsync(Name, "old", TestContext.Current.CancellationToken);
        await Store.DeleteAsync(Name, TestContext.Current.CancellationToken);
        _vault.DeletionDelay = 3;

        await Store.SetAsync(Name, "new", TestContext.Current.CancellationToken);

        Assert.Equal("new", await Store.FindAsync(Name, TestContext.Current.CancellationToken));
    }

    // Waits end at once.
    private sealed class InstantTime : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            base.CreateTimer(callback, state, TimeSpan.Zero, period);
    }
}
