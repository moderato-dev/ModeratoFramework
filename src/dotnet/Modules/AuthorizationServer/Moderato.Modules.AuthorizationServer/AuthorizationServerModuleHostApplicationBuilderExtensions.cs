using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.Modularity;
using Moderato.Modules.AuthorizationServer.Infrastructure.Database;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.Settings;
using Moderato.Settings.Abstractions;
using OpenIddict.Server;
using OpenIddict.Validation;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer;

/// <summary>Adds the authorization server to a host.</summary>
public static class AuthorizationServerModuleHostApplicationBuilderExtensions
{
    private const string TestingEnvironment = "Testing";

    // Right after OpenIddict has read the address of the request.
    private const int AfterRequestAddress = int.MinValue + 50_001;
    private const int LastCheck = int.MaxValue - 100_000;

    /// <summary>Makes the app its own OAuth 2.1 authorization server (OpenIddict, ADR-0066): other programs get access
    /// as a user of the app. Needs <c>AddModeratoBff()</c> and <c>AddModeratoIdentity()</c>; <c>MapModules()</c> maps
    /// its screens' API. Options bind from <c>Moderato:AuthorizationServer</c>.</summary>
    /// <exception cref="InvalidOperationException">No database, or no choice about the message to users.</exception>
    public static IHostApplicationBuilder AddAuthorizationServerModule(
        this IHostApplicationBuilder builder,
        Action<AuthorizationServerModuleBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var settings = new AuthorizationServerModuleBuilder();
        configure(settings);
        var database = settings.Database
            ?? throw new InvalidOperationException(
                "The authorization server needs a database: server => server.UseSqlServer(...) or "
                + "UseSqlServerConnectionString(...).");
        if (settings.ConnectionNotice is null)
        {
            throw new InvalidOperationException(
                "Choose whether users hear that a new application got access: server => "
                + "server.UseNewConnectionNotice(...), one of "
                + $"{string.Join(", ", Enum.GetNames<NewConnectionNotice>())}.");
        }

        var services = builder.Services;
        var hasTestKeys = settings.Certificates is null
            && (builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment(TestingEnvironment));
        services.AddSingleton(settings.Groups);
        services.Configure(settings.Effects);
        services.Configure<WorkOriginOptions>(origins => origins.ChannelClaimType = ApplicationKinds.ChannelClaimType);
        services.AddOptions<AuthorizationServerOptions>()
            .BindConfiguration(AuthorizationServerDefaults.SectionName)
            .Configure(options => options.HasCertificates = hasTestKeys || settings.Certificates is not null);
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<
                IValidateOptions<AuthorizationServerOptions>,
                AuthorizationServerOptionsValidator>());

        services.AddDbContext<AuthorizationServerDbContext>(database);
        AddCertificates(services, settings.Certificates);
        services.AddOpenIddict()
            .AddCore(core => core.UseEntityFrameworkCore()
                .UseDbContext<AuthorizationServerDbContext>()
                .ReplaceDefaultEntities<Guid>())
            .AddServer(server =>
            {
                ConfigureServer(server, builder.Environment, hasTestKeys);
                server.RegisterScopes([.. settings.Groups.Names]);
            })
            .AddValidation(ConfigureValidation);
        services.PostConfigure<OpenIddictServerOptions>(CertificateCredentials.PutOnlyReadingLast);

        AddMcpClients(services, settings.McpClients);
        AddConsent(services, settings.ConsentMemory);
        services.AddSettings<ConnectionSettings>(ConnectionSettings.Section, connections => connections
            .Setting(s => s.IsEndedByPasswordChange, SettingLayer.Platform, SettingLayer.Tenant)
            .ChangedWith(SettingLayer.Platform, AuthorizationServerPermissions.SettingsManagePlatform)
            .ChangedWith(SettingLayer.Tenant, AuthorizationServerPermissions.SettingsManageTenant));
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ConnectedUsers>();
        services.AddSingleton<StartConnection>();
        services.AddSingleton<TokenLifetimes>();
        services.AddSingleton<RememberedTokenChecks>();
        services.AddScoped<LiveConnections>();
        services.AddScoped<UserConnections>();
        services.AddScoped<IUserConnections>(provider => provider.GetRequiredService<UserConnections>());
        services.AddScoped<IUserAccessEnder>(provider => provider.GetRequiredService<UserConnections>());
        services.AddScoped<IApplicationConnections, ApplicationConnections>();
        services.AddSingleton<Applications>();
        services.AddSingleton<IApplications>(provider => provider.GetRequiredService<Applications>());
        services.AddSingleton(new PersonalKeyGroups(settings.PersonalKeyGroups));
        services.AddScoped<PersonalKeys>();
        services.AddScoped<IPersonalKeys>(provider => provider.GetRequiredService<PersonalKeys>());
        services.AddSingleton<PersonalKeyLimitPolicy>();
        services.AddSingleton<PersonalKeyChecks>();
        services.AddSingleton<TokenCleanup>();
        services.AddHostedService(provider => provider.GetRequiredService<TokenCleanup>());
        AccessTokenScheme.AddTo(services);
        services.AddSingleton(settings);
        return builder.AddModule<AuthorizationServerModule>();
    }

    private static void AddMcpClients(IServiceCollection services, Action<McpClientSettings>? choose)
    {
        // Before AddSettings: configuration goes over the choice in code. For every tenant too, hence ConfigureAll.
        if (choose is not null)
            services.ConfigureAll(choose);
        services.AddPermissions(AuthorizationServerPermissions.All);
        services.AddSettings<McpClientSettings>(McpClientSettings.Section, clients => clients
            .Setting(s => s.Policy, SettingLayer.Platform, SettingLayer.Tenant)
            .Setting(s => s.VerifiedClients, SettingLayer.Platform, SettingLayer.Tenant)
            .Setting(s => s.NamedClients, SettingLayer.Platform, SettingLayer.Tenant)
            .ChangedWith(SettingLayer.Platform, AuthorizationServerPermissions.SettingsManagePlatform)
            .ChangedWith(SettingLayer.Tenant, AuthorizationServerPermissions.SettingsManageTenant))
            .Validate(
                s => s.Policy is { } policy && Enum.IsDefined(policy),
                $"Choose which AI products may connect: server.UseMcpClients(mcp => mcp.Policy = ...) or "
                + $"{McpClientSettings.Section}:{nameof(McpClientSettings.Policy)}, one of "
                + $"{string.Join(", ", Enum.GetNames<McpClientPolicy>())}.")
            .Validate(
                s => s.VerifiedClients.Concat(s.NamedClients).All(McpClientSettings.IsClientId),
                "A client ID is 1 to 100 characters without spaces.");
        ClientMetadataDocuments.AddHttpClient(services);
        services.AddSingleton<McpClientAccess>();
        services.AddSingleton<ClientMetadataDocuments>();
        services.AddSingleton<SelfRegistrationLimiter>();
        services.AddSingleton<SelfRegisteredClients>();
        services.AddSingleton<ClientRegistrationEndpoint>();
    }

    private static void AddConsent(IServiceCollection services, ConsentMemory? memory)
    {
        // As in AddMcpClients: before AddSettings, for every tenant.
        if (memory is not null)
            services.ConfigureAll<ConsentSettings>(consent => consent.Memory = memory);
        services.AddSettings<ConsentSettings>(ConsentSettings.Section, consent => consent
            .Setting(s => s.Memory, SettingLayer.Platform, SettingLayer.Tenant)
            .ChangedWith(SettingLayer.Platform, AuthorizationServerPermissions.SettingsManagePlatform)
            .ChangedWith(SettingLayer.Tenant, AuthorizationServerPermissions.SettingsManageTenant))
            .Validate(
                s => s.Memory is { } chosen && Enum.IsDefined(chosen),
                $"Choose whether a user's consent is remembered: server.UseConsentMemory(...) or "
                + $"{ConsentSettings.Section}:{nameof(ConsentSettings.Memory)}, one of "
                + $"{string.Join(", ", Enum.GetNames<ConsentMemory>())}.");
        services.AddSingleton<PendingConnections>();
        services.AddScoped<Consents>();
        services.AddScoped<ConsentQuestions>();
        services.AddScoped<IReturnStep, ConnectStep>();
    }

    // Read at start, after the module's own choices are validated: that message says what to do.
    private static void AddCertificates(
        IServiceCollection services,
        Func<IServiceProvider, AuthorizationServerCertificates>? certificates) =>
        services.AddOptions<OpenIddictServerOptions>()
            .Configure<IServiceProvider, IOptions<AuthorizationServerOptions>>((server, provider, choices) =>
            {
                _ = choices.Value;
                if (certificates is not null)
                    CertificateCredentials.AddTo(server, certificates(provider));
            })
            .ValidateOnStart();

    private static void ConfigureServer(OpenIddictServerBuilder server, IHostEnvironment environment, bool hasTestKeys)
    {
        server.SetAuthorizationEndpointUris(AuthorizationServerDefaults.AuthorizationPath[1..])
            .SetTokenEndpointUris(AuthorizationServerDefaults.TokenPath[1..])
            .SetRevocationEndpointUris(AuthorizationServerDefaults.RevocationPath[1..])
            .AllowAuthorizationCodeFlow()
            .RequireProofKeyForCodeExchange()
            .AllowRefreshTokenFlow()
            .UseReferenceAccessTokens()
            .UseReferenceRefreshTokens();
        server.Configure(options =>
        {
            options.CodeChallengeMethods.Clear();
            options.CodeChallengeMethods.Add(CodeChallengeMethods.Sha256);
            // Its page needs an inline script and a form to another site; the content security policy allows neither.
            options.ResponseModes.Remove(ResponseModes.FormPost);
        });
        // RequireResourceOfThisApp checks them: the app's address is known per request only.
        server.DisableResourceValidation().IgnoreResourcePermissions();
        // RequireAllowedGroups checks them: a client that registered itself has no stored groups.
        server.IgnoreScopePermissions();

        var host = server.UseAspNetCore();
        if (environment.IsDevelopment())
            host.DisableTransportSecurityRequirement();
        if (hasTestKeys && environment.IsDevelopment())
            server.AddDevelopmentEncryptionCertificate().AddDevelopmentSigningCertificate();
        else if (hasTestKeys)
            server.AddEphemeralEncryptionKey().AddEphemeralSigningKey();

        server.AddEventHandler<OpenIddictServerEvents.ProcessRequestContext>(
            handler => handler.UseSingletonHandler<ShareServerAddress>().SetOrder(AfterRequestAddress));
        server.AddEventHandler<OpenIddictServerEvents.HandleConfigurationRequestContext>(
            handler => handler.UseSingletonHandler<DescribeRegistration>().SetOrder(LastCheck));
        server.AddEventHandler<OpenIddictServerEvents.ValidateAuthorizationRequestContext>(
            handler => handler.UseSingletonHandler<RegisterClientFromMetadata>().SetOrder(int.MinValue));
        server.AddEventHandler<OpenIddictServerEvents.ValidateAuthorizationRequestContext>(
            handler => handler.UseSingletonHandler<RequireResourceOfThisApp>().SetOrder(LastCheck));
        server.AddEventHandler<OpenIddictServerEvents.ValidateTokenRequestContext>(
            handler => handler.UseSingletonHandler<RequireResourceOfThisApp>().SetOrder(LastCheck));
        server.AddEventHandler<OpenIddictServerEvents.ValidateAuthorizationRequestContext>(
            handler => handler.UseScopedHandler<RequireAllowedGroups>().SetOrder(LastCheck));
        server.AddEventHandler<OpenIddictServerEvents.ValidateTokenRequestContext>(
            handler => handler.UseScopedHandler<RequireAllowedGroups>().SetOrder(LastCheck));
        server.AddEventHandler<OpenIddictServerEvents.HandleAuthorizationRequestContext>(
            handler => handler.UseScopedHandler<ConnectSignedInUser>());
        server.AddEventHandler<OpenIddictServerEvents.ApplyAuthorizationResponseContext>(
            handler => handler.UseScopedHandler<SendErrorToClient>().SetOrder(SendErrorToClient.Order));
        server.AddEventHandler<OpenIddictServerEvents.ApplyAuthorizationResponseContext>(
            handler => handler.UseSingletonHandler<ShowErrorToUser>().SetOrder(ShowErrorToUser.Order));
        server.AddEventHandler<OpenIddictServerEvents.HandleTokenRequestContext>(
            handler => handler.UseScopedHandler<LimitTokens>());
    }

    private static void ConfigureValidation(OpenIddictValidationBuilder validation)
    {
        validation.UseLocalServer();
        validation.UseAspNetCore()
            .DisableAccessTokenExtractionFromBodyForm()
            .DisableAccessTokenExtractionFromQueryString();
        validation.EnableAuthorizationEntryValidation();
        validation.AddEventHandler<OpenIddictValidationEvents.ProcessRequestContext>(
            handler => handler.UseSingletonHandler<ShareValidationAddress>().SetOrder(AfterRequestAddress));
    }
}
