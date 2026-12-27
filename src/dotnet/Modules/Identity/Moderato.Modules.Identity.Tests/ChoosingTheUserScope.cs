using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.Modules.Identity.Infrastructure.Database;
using Moderato.MultiTenancy;

namespace Moderato.Modules.Identity.Tests;

public sealed class ChoosingTheUserScope
{
    private const string ConnectionString = "Server=localhost;Database=identity-tests;Integrated "
        + "Security=true;TrustServerCertificate=true";

    [Fact]
    public async Task A_multi_tenant_app_without_a_choice_does_not_start()
    {
        await using var app = Build(isMultiTenant: true, _ => { });

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => app.StartAsync(TestContext.Current.CancellationToken));

        Assert.Contains("UseUsersPerTenant()", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_multi_tenant_app_with_users_per_tenant_starts()
    {
        await using var app = Build(isMultiTenant: true, identity => identity.UseUsersPerTenant());

        await app.StartAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task An_app_without_tenants_has_nothing_to_choose()
    {
        await using var app = Build(isMultiTenant: false, _ => { });

        await app.StartAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task An_app_without_tenants_that_chooses_users_per_tenant_does_not_start()
    {
        await using var app = Build(isMultiTenant: false, identity => identity.UseUsersPerTenant());

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => app.StartAsync(TestContext.Current.CancellationToken));

        Assert.Contains("AddModeratoMultiTenancy()", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_tenants_no_table_has_a_tenant_column()
    {
        await using var app = Build(isMultiTenant: false, _ => { });

        Assert.DoesNotContain(
            Model(app).GetEntityTypes().SelectMany(entity => entity.GetProperties()),
            property => property.Name == "TenantId");
    }

    [Fact]
    public async Task With_users_per_tenant_the_tenant_is_a_column_of_its_own_never_part_of_the_user_id()
    {
        await using var app = Build(isMultiTenant: true, identity => identity.UseUsersPerTenant());
        var model = Model(app);

        Assert.Equal(
            [
                "AppUserRoles", "AspNetUserLogins", "AspNetUsers", "Invitations", "NamedTenantAdmins", "Roles",
                "UserSessions",
            ],
            model.GetEntityTypes().Where(entity => entity.FindProperty("TenantId") is not null)
                .Select(entity => entity.GetTableName()).Order(StringComparer.Ordinal));
        Assert.Equal(
            [nameof(IdentityModuleUser.Id)],
            model.FindEntityType(typeof(IdentityModuleUser))!.FindPrimaryKey()!.Properties.Select(key => key.Name));
        Assert.Contains(
            model.FindEntityType(typeof(IdentityUserLogin<Guid>))!.GetIndexes(),
            index => index.IsUnique && index.Properties.Select(property => property.Name).SequenceEqual(
                ["TenantId", "LoginProvider", "ProviderKey"]));
    }

    private static IModel Model(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Model;
    }

    private static WebApplication Build(bool isMultiTenant, Action<IdentityModuleBuilder> configure)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddSingleton<IServer, TestServer>();
        builder.Services.AddAuthentication();
        if (isMultiTenant)
            builder.Services.AddModeratoMultiTenancy();
        builder.AddMessagingWithoutRelay();
        builder.AddIdentityModule(identity => configure(identity.UseSqlServer(ConnectionString)));
        return builder.Build();
    }
}
