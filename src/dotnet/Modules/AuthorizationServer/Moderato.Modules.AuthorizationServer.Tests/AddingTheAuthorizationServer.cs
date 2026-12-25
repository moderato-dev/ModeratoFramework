using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.Migrations;

namespace Moderato.Modules.AuthorizationServer.Tests;

// No test reaches the database: starting the host opens no connection.
public sealed class AddingTheAuthorizationServer
{
    private const string Section = "Moderato:AuthorizationServer";

    [Fact]
    public async Task Production_does_not_start_without_a_choice_for_the_certificates()
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => StartAsync("Production"));

        Assert.Contains("UseKeyVaultCertificates", exception.Message, StringComparison.Ordinal);
        Assert.Contains("UseCertificates", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public Task Production_starts_with_certificates_of_the_host() => StartAsync(
        "Production",
        server => server.UseCertificates(_ => TestCertificates.Both(TestCertificates.Create(2040))));

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    public Task Development_starts_without_certificates(string environment) => StartAsync(environment);

    [Fact]
    public async Task A_certificate_without_its_private_key_stops_the_start()
    {
        using var certificate = TestCertificates.Create(2040);
        using var publicPart = System.Security.Cryptography.X509Certificates.X509CertificateLoader.LoadCertificate(
            certificate.RawData);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => StartAsync("Production", server => server.UseCertificates(_ => TestCertificates.Both(publicPart))));

        Assert.Contains("private key", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("RememberTokenCheckFor", null)]
    [InlineData("RememberTokenCheckFor", "-00:00:01")]
    [InlineData("MaximumLifetimes:AccessToken", null)]
    [InlineData("MaximumLifetimes:RefreshToken", null)]
    [InlineData("MaximumLifetimes:UnusedRefreshToken", null)]
    [InlineData("MaximumLifetimes:RefreshToken", "00:00:00")]
    [InlineData("PlatformMaximumLifetimes:AccessToken", "00:00:00")]
    [InlineData("TenantMaximumLifetimes:acme:AccessToken", "00:10:00")]
    [InlineData("SelfRegistration:PermitLimit", "0")]
    public async Task A_setting_that_is_missing_or_wrong_stops_the_start(string setting, string? value)
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => StartAsync("Testing", setting: (setting, value)));

        Assert.Contains($"{Section}:{setting.Split(':')[0]}", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_app_that_does_not_choose_which_AI_products_may_connect_does_not_start()
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => StartAsync("Testing", mcpClients: null));

        Assert.Contains("UseMcpClients", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public Task Which_AI_products_may_connect_can_come_from_the_configuration() =>
        StartAsync("Testing", mcpClients: null, setting: ("McpClients:Policy", "VerifiedOnly"));

    [Fact]
    public async Task An_app_that_does_not_choose_whether_consent_is_remembered_does_not_start()
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => StartAsync("Testing", setting: ("Consent:Memory", null)));

        Assert.Contains("UseConsentMemory", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_app_without_app_users_does_not_start()
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => StartAsync("Testing", hasAppUsers: false));

        Assert.Contains("AddModeratoIdentity", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_module_without_a_database_is_refused() => Assert.Throws<InvalidOperationException>(
        () => WebApplication.CreateSlimBuilder().AddAuthorizationServerModule(_ => { }));

    [Fact]
    public void A_module_without_a_choice_about_the_message_to_users_is_refused()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => WebApplication.CreateSlimBuilder()
            .AddAuthorizationServerModule(server => server.UseSqlServer("Server=nowhere;Database=none")));

        Assert.Contains("UseNewConnectionNotice", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_permission_group_with_a_permission_nobody_declares_stops_the_start()
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => StartAsync("Testing", server => server.AddPermissionGroup("read", "shop.orders.raed")));

        Assert.Contains("shop.orders.raed", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("read all", "shop.orders.read")]
    [InlineData("offline_access", "shop.orders.read")]
    [InlineData("read")]
    [InlineData("read", "shop.orders read")]
    public Task A_permission_group_needs_a_scope_name_and_permissions(string name, params string[] permissions) =>
        Assert.ThrowsAsync<ArgumentException>(
            () => StartAsync("Testing", server => server.AddPermissionGroup(name, permissions)));

    [Fact]
    public void A_permission_group_says_what_its_permissions_do()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.AddAuthorizationServerModule(server => server
            .UseSqlServer("Server=nowhere;Database=none")
            .UseNewConnectionNotice(NewConnectionNotice.None)
            .AddPermissionGroup("read", PermissionEffect.Reads, "shop.orders.read")
            .AddPermissionGroup("work", PermissionEffect.Changes, "shop.orders.read", "shop.orders.change")
            .AddPermissionGroup("other", "shop.stock.count"));

        using var services = builder.Services.BuildServiceProvider();
        var permissions = services.GetRequiredService<IOptions<PermissionOptions>>().Value;

        Assert.Equal(PermissionEffect.Reads, permissions.EffectOf("shop.orders.read"));
        Assert.Equal(PermissionEffect.Changes, permissions.EffectOf("shop.orders.change"));
        Assert.Null(permissions.EffectOf("shop.stock.count"));
    }

    [Fact]
    public void The_migrator_uses_the_modules_own_connection_string() => Assert.Equal(
        ["AuthorizationServer"],
        new MigratorBuilder().AddAuthorizationServer().Steps.Select(step => step.ConnectionStringName));

    private static async Task StartAsync(
        string environment,
        Action<AuthorizationServerModuleBuilder>? server = null,
        (string Name, string? Value)? setting = null,
        bool hasAppUsers = true,
        McpClientPolicy? mcpClients = McpClientPolicy.None)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        var settings = new Dictionary<string, string?>
        {
            [$"{Section}:RememberTokenCheckFor"] = "00:00:30",
            [$"{Section}:MaximumLifetimes:AccessToken"] = "01:00:00",
            [$"{Section}:MaximumLifetimes:RefreshToken"] = "30.00:00:00",
            [$"{Section}:MaximumLifetimes:UnusedRefreshToken"] = "14.00:00:00",
            [$"{Section}:Consent:Memory"] = "AlwaysAsk",
            ["Moderato:Bff:Authority"] = "https://idp.test/",
            ["Moderato:Bff:ClientId"] = "app",
        };
        if (setting is { } changed)
            settings[$"{Section}:{changed.Name}"] = changed.Value;
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddSingleton<TimeProvider>(
            new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero)));
        builder.Services.AddKeyedSingleton<Microsoft.Extensions.Caching.Distributed.IDistributedCache>(
            BffDefaults.SessionStoreKey,
            new Microsoft.Extensions.Caching.Distributed.MemoryDistributedCache(
                Options.Create(new Microsoft.Extensions.Caching.Memory.MemoryDistributedCacheOptions())));
        builder.Services.AddAuthorization();
        builder.AddModeratoBff();
        if (hasAppUsers)
            builder.AddModeratoIdentity(identity => identity.UseInMemoryAppUserStore());
        builder.AddAuthorizationServerModule(module =>
        {
            module.UseSqlServer("Server=nowhere;Database=none");
            module.UseNewConnectionNotice(NewConnectionNotice.None);
            if (mcpClients is { } policy)
                module.UseMcpClients(mcp => mcp.Policy = policy);
            server?.Invoke(module);
        });

        await using var app = builder.Build();
        await app.StartAsync(TestContext.Current.CancellationToken);
    }
}
