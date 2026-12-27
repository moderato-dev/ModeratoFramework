using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.Auditing;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Auditing.Primitives;
using Moderato.Context;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Jobs;
using Moderato.Jobs.Abstractions;
using Moderato.Messaging;
using Moderato.Modularity;
using Moderato.Modules.Settings.Application;
using Moderato.Modules.Settings.Infrastructure;
using Moderato.Modules.Settings.Infrastructure.Database;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Settings;
using Moderato.Settings.Abstractions;

namespace Moderato.Modules.Settings;

/// <summary>
/// The settings module (ADR-0058): stores the values the platform admin and the tenants give to the settings of every
/// module, and feeds them to the native options. Added by the host with
/// <see cref="SettingsModuleHostApplicationBuilderExtensions.AddSettingsModule"/>.
/// </summary>
public sealed class SettingsModule : IFrameworkModule
{
    /// <summary>The module name: schema, messaging, and the name to list in <c>AuditedModules</c>.</summary>
    public const string ModuleName = SettingsTables.Schema;

    /// <summary>The entity type of a stored value in the audit records.</summary>
    public const string AuditedEntityType = "setting";

    /// <summary>The entity type of a limit or lock in the audit records.</summary>
    public const string AuditedLimitEntityType = "setting-limit";

    /// <inheritdoc />
    public string Name => ModuleName;

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">Added with <c>AddModule&lt;SettingsModule&gt;()</c> instead of
    /// <c>AddSettingsModule(...)</c>.</exception>
    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        var settings = services.LastOrDefault(
            d => d.ServiceType == typeof(SettingsModuleBuilder))?.ImplementationInstance as SettingsModuleBuilder
            ?? throw new InvalidOperationException(
                "The settings module needs a database: add it with builder.AddSettingsModule(settings => "
                + "settings.UseSqlServer(...)).");

        services.TryAddSingleton(TimeProvider.System);
        services.AddModeratoContext();
        services.AddAuthorizationCore();
        services.AddDbContext<SettingsDbContext>(settings.Database!);
        services.AddAuditPolicy(ModuleName, AuditLevel.Full);
        services.AddMessaging(ModuleName, messaging => messaging
            .UseEntityFrameworkOutbox<SettingsDbContext>()
            .UseEntityFrameworkAuditing<SettingsDbContext>(audited => audited
                .Entity<SettingValueRow>(AuditedEntityType, row => $"{row.Layer}/{row.Key}")
                .Entity<SettingLimitRow>(AuditedLimitEntityType, row => $"{row.Layer}/{row.Key}")));

        services.AddSingleton(provider => new SettingValues(
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetServices<SettingsDefinition>(),
            provider.GetRequiredService<ILogger<SettingValues>>()));
        services.AddSingleton<ISettingValueSource>(provider => provider.GetRequiredService<SettingValues>());
        services.AddOptions<SettingsRefreshOptions>()
            .BindConfiguration(SettingsRefreshOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        if (settings.IsDatabaseSecretStore)
            AddDatabaseSecretStore(services);
        services.AddSingleton<IHostedService>(provider => new SettingValuesRefresher(
            provider.GetRequiredService<SettingValues>(),
            provider.GetRequiredService<IOptions<SettingsRefreshOptions>>(),
            provider.GetRequiredService<IServiceProviderIsService>(),
            provider.GetRequiredService<TimeProvider>()));
        services.AddScoped<ISettingValueStore>(provider => new SettingValueStore(
            provider.GetRequiredService<SettingsDbContext>(),
            provider.GetRequiredService<SettingValues>(),
            new SecretChanges(
                provider.GetService<ISecretStore>,
                provider.GetRequiredService<ILogger<SecretChanges>>()),
            provider.GetRequiredService<ICurrentUser>(),
            provider.GetRequiredService<TimeProvider>()));
        services.AddScoped<ISettingCorrectionStore>(provider => new SettingCorrectionStore(
            provider.GetRequiredService<SettingsDbContext>(),
            provider.GetRequiredService<TimeProvider>()));
        services.AddJobs(ModuleName, jobs => jobs
            .AddJob<CorrectSettingValuesJob>()
            .AddRecurring(
                CorrectSettingValuesJob.Name,
                new CorrectSettingValuesArgs(),
                JobSchedule.Every(TimeSpan.FromMinutes(5)),
                "Etc/UTC",
                RecurringScope.Host));
        services.Replace(ServiceDescriptor.Scoped<ISettingsWriter>(provider => new SettingsWriter(
            provider,
            provider.GetServices<SettingsDefinition>(),
            provider.GetRequiredService<ISettingValueStore>(),
            provider.GetService<ITenantContext>())));
    }

    private static void AddDatabaseSecretStore(IServiceCollection services)
    {
        services.AddDataProtection();
        services.AddSecretStore(provider => new DatabaseSecretStore(
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<IDataProtectionProvider>()));
        services.AddSingleton<IHostedService>(provider => new KeyRingCheck(
            provider.GetRequiredService<ISecretStore>(),
            provider.GetRequiredService<IOptions<KeyManagementOptions>>()));
    }
}
