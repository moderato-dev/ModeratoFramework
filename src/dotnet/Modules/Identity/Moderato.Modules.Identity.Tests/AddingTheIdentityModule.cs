using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Bff.SqlServer;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.Modules.Identity.Infrastructure.Database;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Moderato.Modules.Identity.Tests;

public sealed class AddingTheIdentityModule
{
    private const string ConnectionString = "Server=localhost;Database=identity-tests;Integrated "
        + "Security=true;TrustServerCertificate=true";

    [Fact]
    public void The_module_registers_Identity_with_the_sign_in_manager_and_password_reset_tokens()
    {
        using var services = Build(identity => identity.UseSqlServer(ConnectionString));
        using var scope = services.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<SignInManager<IdentityModuleUser>>());
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
        Assert.True(users.SupportsUserPassword);
        Assert.True(users.SupportsUserLockout);
        Assert.True(users.SupportsUserLogin);
        Assert.True(users.SupportsUserClaim);
        Assert.Contains(
            TokenOptions.DefaultProvider,
            services.GetRequiredService<IOptions<IdentityOptions>>().Value.Tokens.ProviderMap.Keys);
    }

    [Fact]
    public void The_accounts_live_in_the_identity_schema_without_Identity_roles()
    {
        using var services = Build(identity => identity.UseSqlServer(ConnectionString));
        using var scope = services.CreateScope();
        var model = scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Model;

        Assert.All(model.GetEntityTypes(), entity => Assert.Equal(IdentityModuleTables.Schema, entity.GetSchema()));
        Assert.Equal(
            [
                "AppUserRoles",
                "AspNetUserClaims",
                "AspNetUserLogins",
                "AspNetUserPasskeys",
                "AspNetUserTokens",
                "AspNetUsers",
                "InboxMessages",
                "Invitations",
                "OutboxMessages",
                "Roles",
                "SecondSteps",
                "UserProfiles",
                "UserSessions",
            ],
            model.GetEntityTypes().Select(entity => entity.GetTableName()).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Every_string_column_has_a_length_or_an_explicit_column_type()
    {
        using var services = Build(identity => identity.UseSqlServer(ConnectionString));

        SchemaAssert.EveryStringColumnHasALength<IdentityModuleDbContext>(services);
    }

    [Fact]
    public void Login_keys_fit_a_SQL_Server_index_and_an_OpenID_Connect_subject()
    {
        using var services = Build(identity => identity.UseSqlServer(ConnectionString));
        using var scope = services.CreateScope();
        var login = scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Model.FindEntityType(
            typeof(IdentityUserLogin<Guid>))!;

        Assert.Equal(128, login.FindProperty(nameof(IdentityUserLogin<Guid>.LoginProvider))!.GetMaxLength());
        Assert.Equal(256, login.FindProperty(nameof(IdentityUserLogin<Guid>.ProviderKey))!.GetMaxLength());
    }

    [Fact]
    public void Without_a_database_the_module_refuses_to_be_added() =>
        Assert.Throws<InvalidOperationException>(() => Build(_ => { }));

    [Fact]
    public async Task Without_messaging_for_its_events_the_host_does_not_start()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddAuthentication();
        builder.AddIdentityModule(identity => identity.UseSqlServer(ConnectionString));
        await using var app = builder.Build();

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => app.StartAsync(TestContext.Current.CancellationToken));

        Assert.Contains("AddModeratoMessaging", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_connection_string_without_its_own_setting_falls_back_to_the_named_default()
    {
        using var services = Build(
            identity => identity.UseSqlServerConnectionString("Identity", fallbackName: "Default"),
            new() { ["ConnectionStrings:Default"] = ConnectionString });
        using var scope = services.CreateScope();

        Assert.Contains(
            "identity-tests",
            scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Database.GetConnectionString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_connection_string_with_its_own_setting_wins_over_the_fallback()
    {
        using var services = Build(
            identity => identity.UseSqlServerConnectionString("Identity", fallbackName: "Default"),
            new()
            {
                ["ConnectionStrings:Default"] = "Server=localhost;Database=default-database;Integrated Security=true",
                ["ConnectionStrings:Identity"] = ConnectionString
            });
        using var scope = services.CreateScope();

        Assert.Contains(
            "identity-tests",
            scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Database.GetConnectionString(),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_module_is_asked_to_keep_a_session_before_the_session_store_in_any_order(bool isModuleFirst)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.AddInMemoryCollection([new("ConnectionStrings:Default", ConnectionString)]);
        builder.Services.AddAuthentication();
        if (isModuleFirst)
            builder.AddIdentityModule(identity => identity.UseSqlServer(ConnectionString));
        builder.AddModeratoBffSqlServerSessionStore("Default");
        if (!isModuleFirst)
            builder.AddIdentityModule(identity => identity.UseSqlServer(ConnectionString));
        using var services = builder.Services.BuildServiceProvider();

        // The last one is asked first.
        Assert.Equal(
            ["SqlUserSessions", nameof(UserSessions)],
            services.GetServices<IUserSessions>().Select(sessions => sessions.GetType().Name));
    }

    private static ServiceProvider Build(
        Action<IdentityModuleBuilder> configure,
        Dictionary<string, string?>? settings = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        if (settings is not null)
            builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddAuthentication();   // the host's, as AddModeratoBff adds it
        builder.AddIdentityModule(configure);
        return builder.Services.BuildServiceProvider();
    }
}
