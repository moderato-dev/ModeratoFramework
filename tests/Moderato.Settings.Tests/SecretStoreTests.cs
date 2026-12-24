namespace Moderato.Settings.Tests;

/// <summary>What every <see cref="ISecretStore"/> does. A new adapter derives a test class from it.</summary>
public abstract class SecretStoreTests
{
    // Another tenant and another setting per test class run: a real store may keep what an earlier run left.
    private readonly string _acme = $"Tenant/{Guid.NewGuid()}/Shop:Mail:Password";
    private readonly string _globex = $"Tenant/{Guid.NewGuid()}/Shop:Mail:Password";

    protected abstract ISecretStore Store { get; }

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_secret_that_was_never_set_is_not_found() =>
        Assert.Null(await Store.FindAsync(_acme, CancellationToken));

    [Theory]
    [InlineData("hunter2")]
    [InlineData(" spaces, \"quotes\" and é漢🔑 ")]
    [InlineData("-----BEGIN KEY-----\nline\n-----END KEY-----\n")]
    public async Task A_secret_is_read_as_it_was_set(string value)
    {
        await Store.SetAsync(_acme, value, CancellationToken);

        Assert.Equal(value, await Store.FindAsync(_acme, CancellationToken));
    }

    [Fact]
    public async Task Setting_it_again_replaces_it()
    {
        await Store.SetAsync(_acme, "old", CancellationToken);
        await Store.SetAsync(_acme, "new", CancellationToken);

        Assert.Equal("new", await Store.FindAsync(_acme, CancellationToken));
    }

    [Fact]
    public async Task A_deleted_secret_is_not_found_and_can_be_set_again()
    {
        await Store.SetAsync(_acme, "old", CancellationToken);

        await Store.DeleteAsync(_acme, CancellationToken);
        Assert.Null(await Store.FindAsync(_acme, CancellationToken));

        await Store.SetAsync(_acme, "new", CancellationToken);
        Assert.Equal("new", await Store.FindAsync(_acme, CancellationToken));
    }

    [Fact]
    public async Task Deleting_a_secret_that_is_not_there_does_nothing() =>
        await Store.DeleteAsync(_acme, CancellationToken);

    [Fact]
    public async Task Each_tenant_has_its_own_secret()
    {
        await Store.SetAsync(_acme, "of acme", CancellationToken);
        Assert.Null(await Store.FindAsync(_globex, CancellationToken));

        await Store.SetAsync(_globex, "of globex", CancellationToken);
        await Store.DeleteAsync(_acme, CancellationToken);

        Assert.Equal("of globex", await Store.FindAsync(_globex, CancellationToken));
    }

    [Fact]
    public async Task Names_differ_by_case_and_can_be_as_long_as_the_port_allows()
    {
        var name = _acme.PadRight(ISecretStore.NameMaxLength, 'x');
        await Store.SetAsync(name, "lower", CancellationToken);
        await Store.SetAsync(name[..^1] + 'X', "upper", CancellationToken);

        Assert.Equal("lower", await Store.FindAsync(name, CancellationToken));
    }
}
