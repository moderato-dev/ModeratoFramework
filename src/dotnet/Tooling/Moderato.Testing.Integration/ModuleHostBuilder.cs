using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing;
using Moderato.Idempotency.AspNetCore;
using Moderato.Jobs;
using Moderato.Jobs.InMemory;
using Moderato.Messaging;
using Moderato.Messaging.InProcess;
using Moderato.Modularity;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.ServiceDefaults;
using Moderato.Settings;
using Moderato.Units.AspNetCore;

namespace Moderato.Testing.Integration;

/// <summary>Builds a host for one module without an app (ADR-0044): the module, the platform the app's <c>Program</c>
/// gives every module (service defaults with container validation, tenants, auditing, in-process messaging, in-memory
/// jobs and secrets, problem details, ETags, idempotency, current user, tenant resolution), the test authentication
/// scheme, a fake clock, and an in-memory test server. Another module's events come in as messages, so the other module
/// is not installed. Configure before <see cref="StartAsync"/>.</summary>
public sealed class ModuleHostBuilder
{
    private readonly Dictionary<string, string?> _settings = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Moderato:Messaging:Relay:IsEnabled"] = "false",
    };

    private readonly List<Action<IHostApplicationBuilder>> _modules = [];
    private readonly List<Type> _moduleTypes = [];
    private readonly List<Action<IServiceCollection>> _services = [];
    private readonly List<Action<IHostApplicationBuilder>> _hostConfigurations = [];
    private readonly List<Action<IEndpointRouteBuilder>> _endpoints = [];
    private string[] _tenants = [];
    private string[] _cultures = ["en"];
    private bool _isMultiTenant = true;
    private bool _isStarted;

    private ModuleHostBuilder()
    {
    }

    /// <summary>Starts a host for <typeparamref name="TModule"/>.</summary>
    /// <typeparam name="TModule">The module under test.</typeparam>
    /// <returns>A new builder.</returns>
    public static ModuleHostBuilder For<TModule>()
        where TModule : class, IModule, new() => new ModuleHostBuilder().AddModule<TModule>();

    /// <summary>Adds another module the module under test needs (a subset host); installed after the earlier
    /// ones.</summary>
    /// <typeparam name="TModule">The module.</typeparam>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">The module was added already, or the host started.</exception>
    public ModuleHostBuilder AddModule<TModule>()
        where TModule : class, IModule, new()
    {
        EnsureNotStarted();
        if (_moduleTypes.Contains(typeof(TModule)))
            throw new InvalidOperationException($"Module {typeof(TModule).Name} is added once to a module host.");

        _moduleTypes.Add(typeof(TModule));
        _modules.Add(builder => builder.AddModule<TModule>());
        return this;
    }

    /// <summary>Overrides one configuration value (key with <c>:</c> separators).</summary>
    /// <param name="key">The configuration key.</param>
    /// <param name="value">The value.</param>
    /// <returns>This builder.</returns>
    public ModuleHostBuilder WithSetting(string key, string? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        EnsureNotStarted();
        _settings[key] = value;
        return this;
    }

    /// <summary>Overrides <c>ConnectionStrings:{name}</c>, e.g. with a
    /// <see cref="TestDatabase.ConnectionString"/>.</summary>
    /// <param name="name">The connection string name the module reads.</param>
    /// <param name="connectionString">The connection string.</param>
    /// <returns>This builder.</returns>
    public ModuleHostBuilder WithConnectionString(string name, string connectionString) =>
        WithSetting($"ConnectionStrings:{name}", connectionString);

    /// <summary>
    /// The tenants of the host (<c>Moderato:MultiTenancy:Tenants</c>). Default: none (a host without tenants).
    /// </summary>
    /// <param name="tenantIds">The tenant ids (GUIDs); slug and name are <c>tenant-1</c>, <c>tenant-2</c>, …</param>
    /// <returns>This builder.</returns>
    public ModuleHostBuilder WithTenants(params string[] tenantIds)
    {
        ArgumentNullException.ThrowIfNull(tenantIds);
        EnsureNotStarted();
        _tenants = tenantIds;
        return this;
    }

    /// <summary>For a module of a single-tenant app: the host registers no multi-tenancy, so there is no
    /// <c>ITenantContext</c> and a signed-in user needs no tenant.</summary>
    /// <returns>This builder.</returns>
    public ModuleHostBuilder WithoutMultiTenancy()
    {
        EnsureNotStarted();
        _isMultiTenant = false;
        return this;
    }

    /// <summary>The supported cultures; the first is the default. Default: <c>en</c>.</summary>
    /// <param name="cultures">Culture names, e.g. <c>"en", "nl"</c>.</param>
    /// <returns>This builder.</returns>
    public ModuleHostBuilder WithCultures(params string[] cultures)
    {
        ArgumentNullException.ThrowIfNull(cultures);
        if (cultures.Length == 0)
            throw new ArgumentException("At least one culture.", nameof(cultures));

        EnsureNotStarted();
        _cultures = cultures;
        return this;
    }

    /// <summary>Replaces every registration of <typeparamref name="TService"/> with one instance, e.g. a fake for a
    /// port.</summary>
    /// <typeparam name="TService">The service type.</typeparam>
    /// <param name="implementation">The instance; a singleton from now on.</param>
    /// <returns>This builder.</returns>
    public ModuleHostBuilder ReplaceService<TService>(TService implementation)
        where TService : class
    {
        ArgumentNullException.ThrowIfNull(implementation);
        return ConfigureServices(services =>
        {
            services.RemoveAll<TService>();
            services.AddSingleton(implementation);
        });
    }

    /// <summary>Changes the services after the module and the platform registered theirs.</summary>
    /// <param name="configure">Changes the services.</param>
    /// <returns>This builder.</returns>
    public ModuleHostBuilder ConfigureServices(Action<IServiceCollection> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        EnsureNotStarted();
        _services.Add(configure);
        return this;
    }

    /// <summary>The escape hatch: changes the host builder after the modules were added, e.g. installs the audit module
    /// (<c>builder.AddAuditModule(...)</c>) when a test needs the audit store.</summary>
    /// <param name="configure">Changes the host builder.</param>
    /// <returns>This builder.</returns>
    public ModuleHostBuilder ConfigureHost(Action<IHostApplicationBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        EnsureNotStarted();
        _hostConfigurations.Add(configure);
        return this;
    }

    /// <summary>Maps endpoints the app's <c>Program</c> maps and the module does not, e.g. the MCP endpoint of its
    /// tools.</summary>
    /// <param name="map">Maps them, after those of the modules.</param>
    /// <returns>This builder.</returns>
    public ModuleHostBuilder MapEndpoints(Action<IEndpointRouteBuilder> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        EnsureNotStarted();
        _endpoints.Add(map);
        return this;
    }

    /// <summary>
    /// Builds and starts the host, so a module that cannot be composed fails here and not in the first test.
    /// </summary>
    /// <param name="cancellationToken">Cancels the start.</param>
    /// <returns>The running host; dispose it.</returns>
    public async Task<ModuleHost> StartAsync(CancellationToken cancellationToken)
    {
        EnsureNotStarted();
        if (!_isMultiTenant && _tenants.Length > 0)
            throw new InvalidOperationException("WithTenants and WithoutMultiTenancy exclude each other.");

        _isStarted = true;

        var time = new FakeTimeProvider();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(Settings());

        // The order of the app's Program.cs.
        builder.AddModeratoServiceDefaults();
        if (_isMultiTenant)
            builder.Services.AddModeratoMultiTenancy(builder.Configuration);
        builder.Services.AddModeratoAuditing();
        builder.AddModeratoMessaging(messaging => messaging.UseInProcess());
        builder.AddModeratoJobs(jobs => jobs.UseInMemory(options => options.IsWorkerEnabled = false));
        foreach (var addModule in _modules)
            addModule(builder);
        foreach (var configure in _hostConfigurations)
            configure(builder);
        builder.Services.TryAddSingleton<ISecretStore>(new InMemorySecretStore());

        builder.Services.AddModeratoProblemDetails();
        builder.Services.AddModeratoEndpoints();
        builder.Services.AddModeratoETags();
        builder.Services.AddModeratoIdempotency();
        builder.Services.AddModeratoCurrentUser();
        if (_isMultiTenant)
            builder.Services.AddModeratoTenantResolution(tenants => tenants.UseClaim());
        builder.Services.AddModeratoTestAuthentication();
        builder.Services.RemoveAll<TimeProvider>();
        builder.Services.AddSingleton<TimeProvider>(time);
        OutboundCalls.RefuseRealCalls(builder.Services);
        foreach (var configure in _services)
            configure(builder.Services);

        var app = builder.Build();
        app.UseModeratoServiceDefaults();
        app.UseRequestLocalization(localization => localization
            .SetDefaultCulture(_cultures[0])
            .AddSupportedCultures(_cultures)
            .AddSupportedUICultures(_cultures));
        app.UseModeratoProblemDetails();
        var hasUnits = app.Services.GetRequiredService<IServiceProviderIsService>().IsService(typeof(UnitLinks));
        if (hasUnits)
            app.UseModeratoUnitAddress();
        app.UseAuthentication();
        app.UseModeratoCurrentUser();
        if (_isMultiTenant)
            app.UseModeratoTenantResolution();
        if (hasUnits)
            app.UseModeratoUnitResolution();
        app.UseAuthorization();
        // The test user meets every sign-in requirement.
        app.Use((context, next) =>
        {
            context.Features.Set(CheckedSignIn.Instance);
            return next(context);
        });
        app.UseModeratoIdempotency();
        app.MapModules();
        app.MapModeratoHealthEndpoints();

        try
        {
            foreach (var map in _endpoints)
                map(app);
            await app.StartAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await app.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        return new ModuleHost(app, time);
    }

    private Dictionary<string, string?> Settings()
    {
        var settings = new Dictionary<string, string?>(_settings, StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < _tenants.Length; i++)
        {
            settings.TryAdd($"Moderato:MultiTenancy:Tenants:{i}:Id", _tenants[i]);
            settings.TryAdd($"Moderato:MultiTenancy:Tenants:{i}:Slug", $"tenant-{i + 1}");
            settings.TryAdd($"Moderato:MultiTenancy:Tenants:{i}:Name", $"tenant-{i + 1}");
        }
        return settings;
    }

    private void EnsureNotStarted()
    {
        if (_isStarted)
        {
            throw new InvalidOperationException(
                "The module host has started; settings, modules and services are fixed. Configure the builder before "
                + "StartAsync.");
        }
    }
}
