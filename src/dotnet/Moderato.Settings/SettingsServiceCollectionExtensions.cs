using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings;

/// <summary>Registers a module's settings.</summary>
public static class SettingsServiceCollectionExtensions
{
    /// <summary>Adds a settings class: code → configuration → platform → tenant. Read it with
    /// <c>IOptionsSnapshot&lt;T&gt;</c>, in a singleton <c>IOptionsMonitor&lt;T&gt;.Get(tenant ID)</c>.</summary>
    /// <param name="services">The services.</param>
    /// <param name="section">The configuration section, <c>&lt;Module&gt;:&lt;Name&gt;</c>; prefix of the keys.</param>
    /// <param name="define">Defines each setting, its layers and the permissions.</param>
    public static OptionsBuilder<TSettings> AddSettings<TSettings>(
        this IServiceCollection services,
        string section,
        Action<SettingsBuilder<TSettings>> define)
        where TSettings : class, new()
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(section);
        ArgumentNullException.ThrowIfNull(define);

        if (services.Select(service => service.ImplementationInstance).OfType<SettingsDefinition>().Any(
            other => other.SettingsType == typeof(TSettings)
                || string.Equals(other.Section, section, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(
                $"The settings '{section}' ({typeof(TSettings).Name}) are added twice.");
        }

        var builder = new SettingsBuilder<TSettings>();
        define(builder);
        var definition = builder.Build(section);
        services.AddSingleton<SettingsDefinition>(definition);

        services.AddSingleton<IConfigureOptions<TSettings>>(provider => new ConfiguredSettings<TSettings>(
            definition,
            provider.GetRequiredService<IConfiguration>()));
        services.AddSingleton<IPostConfigureOptions<TSettings>>(provider => new StoredSettings<TSettings>(
            definition,
            provider.GetService<ISettingValueSource>()));
        services.AddSingleton<IValidateOptions<TSettings>>(
            provider => new TenantSettingsValidator<TSettings>(provider));
        if (definition.Settings.FirstOrDefault(setting => setting.IsSecret) is { } secret)
        {
            services.AddSingleton<IValidateOptions<TSettings>>(provider => new SecretStoreValidator<TSettings>(
                secret,
                provider.GetRequiredService<IServiceProviderIsService>()));
        }

        services.TryAddSingleton<ISecretReader>(provider => new SecretReader(
            provider.GetRequiredService<IConfiguration>(),
            provider.GetService<ISecretStore>));
        services.AddSingleton<IOptionsChangeTokenSource<TSettings>>(
            provider => new SettingsChangeTokenSource<TSettings>(
                provider.GetRequiredService<IConfiguration>().GetReloadToken));
        services.AddSingleton<IOptionsChangeTokenSource<TSettings>>(provider =>
            provider.GetService<ISettingValueSource>() is { } source
                ? new SettingsChangeTokenSource<TSettings>(source.GetReloadToken)
                : new SettingsChangeTokenSource<TSettings>(() => NeverChanges));
        services.AddSingleton<IOptionsMonitorCache<TSettings>>(_ => new SettingsCache<TSettings>());
        services.AddScoped<IOptionsSnapshot<TSettings>>(provider => new ScopedSettings<TSettings>(
            provider.GetRequiredService<IOptionsMonitor<TSettings>>(),
            provider.GetService<ITenantContext>()));
        services.AddSingleton<IOptions<TSettings>>(_ => new UnchangingSettings<TSettings>());
        services.TryAddScoped<ISettingsWriter>(_ => new ReadOnlySettings());
        services.TryAddScoped<ISettingInspector>(provider => new SettingInspector(
            provider,
            provider.GetServices<SettingsDefinition>(),
            provider.GetService<ITenantContext>()));
        return services.AddOptions<TSettings>().ValidateOnStart();
    }

    private static Microsoft.Extensions.Primitives.CancellationChangeToken NeverChanges =>
        new(CancellationToken.None);
}
