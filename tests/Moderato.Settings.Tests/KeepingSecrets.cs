using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings.Tests;

public sealed class KeepingSecrets : IDisposable
{
    private const string Password = "Shop:Mail:Password";
    private const string Secret = "hunter2";

    private static readonly TenantId Acme = new(Guid.Parse("01980000-0000-7000-8000-00000000000a"));

    private readonly StoredValues _stored = new();
    private readonly SecretsInMemory _secrets = new();

    public void Dispose() => _stored.Dispose();

    [Fact]
    public async Task A_host_with_a_secret_setting_and_no_store_does_not_start()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        AddMailSettings(builder.Services);
        using var host = builder.Build();

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => host.StartAsync(TestContext.Current.CancellationToken));

        Assert.Contains($"'{Password}' is a secret setting", exception.Message, StringComparison.Ordinal);
        Assert.Contains("AddAzureKeyVaultSecretStore", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_host_with_its_own_store_starts()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        AddMailSettings(builder.Services);
        builder.Services.AddSecretStore(_ => _secrets);
        using var host = builder.Build();

        await host.StartAsync(TestContext.Current.CancellationToken);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task The_setting_holds_a_reference_and_the_reader_gives_the_value()
    {
        await using var services = Services();
        await _secrets.SetAsync($"Tenant/{Acme}/{Password}", Secret, TestContext.Current.CancellationToken);
        _stored.Store(SettingLayer.Tenant, Acme.ToString(), Password, """{"secret":"v1"}""");

        var settings = Read(services, Acme);

        Assert.Equal(new SecretReference($"Tenant/{Acme}/{Password}", "v1"), settings.Password);
        Assert.DoesNotContain(Secret, JsonSerializer.Serialize(settings), StringComparison.Ordinal);
        Assert.Equal(Secret, await ReadAsync(services, settings.Password!));
        Assert.Null(Read(services).Password);
    }

    [Fact]
    public async Task A_tenant_without_its_own_secret_uses_that_of_the_platform()
    {
        await using var services = Services();
        await _secrets.SetAsync($"Platform/{Password}", Secret, TestContext.Current.CancellationToken);
        _stored.Store(SettingLayer.Platform, ISettingValueSource.PlatformScope, Password, """{"secret":"v1"}""");

        Assert.Equal(Secret, await ReadAsync(services, Read(services, Acme).Password!));
    }

    [Fact]
    public async Task A_secret_in_the_configuration_is_a_reference_too()
    {
        await using var services = Services(
            _ => throw new InvalidOperationException("Not needed for a secret in the configuration."),
            (Password, Secret));

        var settings = Read(services, Acme);

        Assert.DoesNotContain(Secret, JsonSerializer.Serialize(settings), StringComparison.Ordinal);
        Assert.Equal(Secret, await ReadAsync(services, settings.Password!));
    }

    [Theory]
    [InlineData("\"hunter2\"")]
    [InlineData("""{"secret":null}""")]
    [InlineData("{}")]
    [InlineData("null")]
    public async Task A_stored_text_is_never_taken_for_a_reference(string json)
    {
        await using var services = Services();
        _stored.Store(SettingLayer.Tenant, Acme.ToString(), Password, json);

        Assert.Null(Read(services, Acme).Password);
    }

    [Fact]
    public async Task A_secret_that_is_gone_from_the_store_is_an_error_that_names_the_setting()
    {
        await using var services = Services();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => ReadAsync(services, new SecretReference($"Platform/{Password}", "v1")));

        Assert.Contains(Password, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_new_secret_does_not_show_in_a_log_or_in_json()
    {
        var change = Assert.Single(new SettingChanges<MailSettings>().SetSecret(s => s.Password, Secret).All);

        Assert.DoesNotContain(Secret, change.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, JsonSerializer.Serialize(change), StringComparison.Ordinal);
        Assert.Equal(Secret, Assert.IsType<SecretValue>(change.Value).Reveal());
    }

    [Fact]
    public void A_reference_cannot_be_set_so_nobody_points_a_setting_at_another_secret() =>
        Assert.Throws<ArgumentException>(() => new SettingChanges<MailSettings>().Set(
            s => s.Password,
            new SecretReference($"Platform/{Password}", "v1")));

    [Fact]
    public void A_secret_has_no_limit() =>
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddSettings<MailSettings>(
            "Shop:Mail",
            settings => settings
                .Setting(s => s.Password)
                .Limit(s => s.Password, SettingLimit.OneOf(new SecretReference("other", "1")))));

    [Fact]
    public void Several_secrets_in_one_setting_are_refused() =>
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddSettings<KeysSettings>(
            "Shop:Keys",
            settings => settings.Setting(s => s.Keys)));

    private static void AddMailSettings(IServiceCollection services) =>
        services.AddSettings<MailSettings>("Shop:Mail", settings => settings
            .Setting(s => s.Password, SettingLayer.Platform, SettingLayer.Tenant)
            .ChangedWith(SettingLayer.Platform, "shop.settings.manage-platform")
            .ChangedWith(SettingLayer.Tenant, "shop.settings.manage-tenant"));

    private static MailSettings Read(IServiceProvider services, TenantId? tenantId = null) =>
        services.GetRequiredService<IOptionsMonitor<MailSettings>>().Get(tenantId?.ToString());

    private static Task<string> ReadAsync(IServiceProvider services, SecretReference reference) =>
        services.GetRequiredService<ISecretReader>().ReadAsync(reference, TestContext.Current.CancellationToken);

    private ServiceProvider Services() => Services(_ => _secrets);

    private ServiceProvider Services(
        Func<IServiceProvider, ISecretStore> store,
        params (string Key, string Value)[] configuration)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(configuration.ToDictionary(c => c.Key, string? (c) => c.Value))
            .Build());
        services.AddModeratoMultiTenancy();
        services.AddSingleton<ISettingValueSource>(_stored);
        services.AddSecretStore(store);
        AddMailSettings(services);
        return services.BuildServiceProvider();
    }

    private sealed class MailSettings
    {
        public SecretReference? Password { get; set; }
    }

    private sealed class KeysSettings
    {
        public IReadOnlyList<SecretReference> Keys { get; set; } = [];
    }

    private sealed class SecretsInMemory : ISecretStore
    {
        private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

        public Task SetAsync(string name, string value, CancellationToken cancellationToken)
        {
            _values[name] = value;
            return Task.CompletedTask;
        }

        public Task<string?> FindAsync(string name, CancellationToken cancellationToken) =>
            Task.FromResult(_values.GetValueOrDefault(name));

        public Task DeleteAsync(string name, CancellationToken cancellationToken)
        {
            _values.Remove(name);
            return Task.CompletedTask;
        }
    }
}
