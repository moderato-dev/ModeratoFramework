using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Identity;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Context;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Files.EntityFrameworkCore;
using Moderato.Localization;
using Moderato.Messaging;
using Moderato.Modularity;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Events;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.Modules.Identity.Infrastructure.Database;

namespace Moderato.Modules.Identity;

/// <summary>Adds the identity module to a host.</summary>
public static class IdentityModuleHostApplicationBuilderExtensions
{
    private const string FilesModuleName = "files";

    /// <summary>Stores the app users of every sign-in scheme in ASP.NET Core Identity
    /// (<see cref="IdentityModuleUser"/>, schema <c>identity</c>): call it before <c>AddModeratoIdentity</c>, which
    /// then uses it as its app user store. The host also adds messaging (<c>AddModeratoMessaging</c>) for the app user
    /// and security events. Identity's options stay ASP.NET Core's.</summary>
    /// <exception cref="InvalidOperationException">No database.</exception>
    public static IHostApplicationBuilder AddIdentityModule(
        this IHostApplicationBuilder builder,
        Action<IdentityModuleBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var settings = new IdentityModuleBuilder();
        configure(settings);
        var database = settings.Database
            ?? throw new InvalidOperationException(
                "The identity module needs a database: identity => identity.UseSqlServer(...) or "
                + "UseSqlServerConnectionString(...).");

        var services = builder.Services;
        services.AddOptions<IdentityModuleOptions>()
            .Configure(options =>
            {
                options.HasUsersPerTenant = settings.HasUsersPerTenant;
                options.SignInHistoryKeptFor = settings.SignInHistoryKeptFor;
            })
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<IdentityModuleOptions>, IdentityModuleOptionsValidator>());
        services.AddOptions<PasswordHashingOptions>()
            .BindConfiguration(PasswordHashingOptions.Section)
            .ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor
            .Singleton<IValidateOptions<PasswordHashingOptions>, PasswordHashingOptionsValidator>());
        services.TryAddSingleton<IPasswordHasher<IdentityModuleUser>, PepperedPasswordHasher>();
        services.AddHostedService<PasswordPepperCheck>();
        services.AddDataProtection();   // the token providers' protector
        services.Configure<IdentityOptions>(identity =>
        {
            identity.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
            // Any character: an email address is a user name too, and o'brien@contoso.com is not in the default list.
            identity.User.AllowedUserNameCharacters = "";
        });
        var identity = services.AddIdentityCore<IdentityModuleUser>()
            .AddUserManager<IdentityModuleUserManager>()
            .AddSignInManager<IdentityModuleSignInManager>()
            .AddDefaultTokenProviders();
        if (settings.BreachedPasswords is { } breached)
        {
            services.AddSingleton(breached);
            identity.AddPasswordValidator<BreachedPasswordValidator>();
            if (breached.HasHaveIBeenPwned)
                HaveIBeenPwned.AddTo(services);
        }

        if (settings.HasUsersPerTenant)
        {
            services.AddDbContext<IdentityModuleDbContext, PerTenantIdentityModuleDbContext>(database);
            services.AddModuleMessaging<PerTenantIdentityModuleDbContext>(settings);
            identity.AddEntityFrameworkStores<PerTenantIdentityModuleDbContext>();
        }
        else
        {
            services.AddDbContext<IdentityModuleDbContext>(database);
            services.AddModuleMessaging<IdentityModuleDbContext>(settings);
            identity.AddEntityFrameworkStores<IdentityModuleDbContext>();
        }

        services.TryAddScoped<IAppUserStore, IdentityAppUserStore>();
        services.TryAddScoped<IUserNames, UserNames>();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IUserSessions, UserSessions>());
        services.AddSingleton<SignInHistoryCleanup>();
        services.AddHostedService(provider => provider.GetRequiredService<SignInHistoryCleanup>());
        services.AddScoped<KnownRoles>();
        services.AddScoped<IUserStore, UserStore>();
        if (settings.HasUsersPerTenant)
            services.AddScoped<ITenantUsers, TenantUsers>();
        services.TryAddScoped<ISecurityEventRecorder, SecurityEventRecorder>();
        services.Configure<ModeratoLocalizationOptions>(
            localization => localization.AddFrameworkResources(
                typeof(IdentityModuleBuilder).Assembly,
                IdentityErrorMessages.GetParameters));
        if (settings.HasModule)
        {
            services.AddSingleton(settings);
            builder.AddModule<IdentityModule>();
        }

        return builder;
    }

    private static void AddModuleMessaging<TDbContext>(this IServiceCollection services, IdentityModuleBuilder settings)
        where TDbContext : IdentityModuleDbContext
    {
        services.AddMessaging(IdentityModuleTables.Schema, messaging =>
        {
            messaging
                .Publishes<AppUserCreatedIntegrationEvent>()
                .Publishes<LoginAddedIntegrationEvent>()
                .Publishes<LoginRemovedIntegrationEvent>()
                .Publishes<AppUserRolesChangedIntegrationEvent>()
                .Publishes<AppUsersMergedIntegrationEvent>()
                .UseEntityFrameworkOutbox<TDbContext>()
                .UseEntityFrameworkAuditing<TDbContext>(audit =>
                {
                    if (settings.HasModule)
                        IdentityModule.Audit(audit);
                });
            foreach (var feature in settings.Features)
                feature.UseMessaging(messaging);

            if (settings.AccountPage?.Build().HasAvatars == true)
            {
                messaging.UseEntityFrameworkFiles<TDbContext>(files => files
                    .StoredIn(FilesModuleName)
                    .Upload(AccountPage.Avatar)
                    .Owner<IdentityModuleUser>(AccountPage.UserEntityType, user => user.Id));
            }
        });
        services.ConfigureDbContext<TDbContext>(
            (provider, options) => options.AddInterceptors(new AppUserEventsInterceptor(provider)));
    }
}
