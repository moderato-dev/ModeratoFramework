using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.MultiTenancy;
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
    /// as a user of the app. Needs <c>AddModeratoBff()</c> and <c>AddModeratoIdentity()</c>; nothing to map. Options
    /// bind from <c>Moderato:AuthorizationServer</c>.</summary>
    /// <exception cref="InvalidOperationException">No database.</exception>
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

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ConnectedUsers>();
        services.AddSingleton<TokenLifetimes>();
        services.AddSingleton<RememberedTokenChecks>();
        services.AddScoped<IUserConnections, UserConnections>();
        services.AddSingleton<IApplications, Applications>();
        services.AddSingleton<TokenCleanup>();
        services.AddHostedService(provider => provider.GetRequiredService<TokenCleanup>());
        AccessTokenScheme.AddTo(services);
        return builder;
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
        });
        // RequireResourceOfThisApp checks them: the app's address is known per request only.
        server.DisableResourceValidation().IgnoreResourcePermissions();

        var host = server.UseAspNetCore();
        if (environment.IsDevelopment())
            host.DisableTransportSecurityRequirement();
        if (hasTestKeys && environment.IsDevelopment())
            server.AddDevelopmentEncryptionCertificate().AddDevelopmentSigningCertificate();
        else if (hasTestKeys)
            server.AddEphemeralEncryptionKey().AddEphemeralSigningKey();

        server.AddEventHandler<OpenIddictServerEvents.ProcessRequestContext>(
            handler => handler.UseSingletonHandler<ShareServerAddress>().SetOrder(AfterRequestAddress));
        server.AddEventHandler<OpenIddictServerEvents.ValidateAuthorizationRequestContext>(
            handler => handler.UseSingletonHandler<RequireResourceOfThisApp>().SetOrder(LastCheck));
        server.AddEventHandler<OpenIddictServerEvents.ValidateTokenRequestContext>(
            handler => handler.UseSingletonHandler<RequireResourceOfThisApp>().SetOrder(LastCheck));
        server.AddEventHandler<OpenIddictServerEvents.HandleAuthorizationRequestContext>(
            handler => handler.UseScopedHandler<ConnectSignedInUser>());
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
