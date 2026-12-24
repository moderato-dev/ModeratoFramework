using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Moderato.Modules.Settings.Tests.Fixtures;
using Moderato.Settings;

namespace Moderato.Modules.Settings.Tests;

public sealed class ProtectingTheKeyRing : IDisposable
{
    private readonly KeyRing _keyRing = new();

    public void Dispose() => _keyRing.Dispose();

    [Fact]
    public async Task A_protected_key_ring_outside_the_database_is_accepted()
    {
        await StartAsync(services =>
        {
            _keyRing.AddTo(services);
            CreateKey(services);
        });

        Assert.NotEmpty(_keyRing.GetAllElements());
    }

    [Fact]
    public async Task A_host_that_does_not_say_where_its_keys_are_does_not_start() =>
        Assert.Contains("where its keys are stored", await RefusalOf(_ => { }), StringComparison.Ordinal);

    [Fact]
    public async Task Unencrypted_keys_are_refused() =>
        Assert.Contains(
            "stored unencrypted",
            await RefusalOf(services => _keyRing.AddTo(services, isProtected: false)),
            StringComparison.Ordinal);

    [Fact]
    public async Task Keys_from_before_the_protection_are_refused()
    {
        var unprotected = new ServiceCollection();
        _keyRing.AddTo(unprotected, isProtected: false);
        CreateKey(unprotected);

        Assert.Contains(
            "from before it was protected",
            await RefusalOf(services => _keyRing.AddTo(services)),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_replaced_store_needs_no_key_ring() =>
        await StartAsync(services => services.Replace(ServiceDescriptor.Singleton<ISecretStore>(new NoSecrets())));

    private static void CreateKey(IServiceCollection services)
    {
        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IDataProtectionProvider>().CreateProtector("test").Protect("x");
    }

    private static async Task<string> RefusalOf(Action<IServiceCollection> configure) =>
        (await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync(configure))).Message;

    private static async Task StartAsync(Action<IServiceCollection> configure)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration["Moderato:Settings:Refresh:IsEnabled"] = "false";
        builder.Services.AddLogging();
        builder.AddSettingsModule(settings => settings
            .UseSqlServer("Server=unused;Database=unused;Integrated Security=true")
            .UseDatabaseSecretStore());
        configure(builder.Services);
        using var host = builder.Build();
        await host.StartAsync(TestContext.Current.CancellationToken);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    private sealed class NoSecrets : ISecretStore
    {
        public Task SetAsync(string name, string value, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<string?> FindAsync(string name, CancellationToken cancellationToken) =>
            Task.FromResult<string?>(null);

        public Task DeleteAsync(string name, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
