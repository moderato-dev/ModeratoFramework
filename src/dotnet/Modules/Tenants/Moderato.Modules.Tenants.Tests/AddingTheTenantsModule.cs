using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Migrations;
using Moderato.Modularity;
using Moderato.Modules.Tenants.Infrastructure.Database;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.AspNetCore;

namespace Moderato.Modules.Tenants.Tests;

public sealed class AddingTheTenantsModule
{
    private const string ConnectionString = "Server=nowhere";

    [Fact]
    public void The_host_has_to_make_every_choice()
    {
        var builder = WebApplication.CreateSlimBuilder();

        var refused = Assert.Throws<InvalidOperationException>(() => builder.AddTenantsModule(_ => { }));

        Assert.Contains("UseSqlServer", refused.Message, StringComparison.Ordinal);
        Assert.Contains("CreatedByPlatformAdmins", refused.Message, StringComparison.Ordinal);
        Assert.Contains("ReserveOldSlugs", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Added_without_its_settings_it_says_how_to_add_it()
    {
        var builder = WebApplication.CreateSlimBuilder();

        var refused = Assert.Throws<InvalidOperationException>(() => builder.AddModule<TenantsModule>());

        Assert.Contains("AddTenantsModule", refused.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Its_catalog_is_used_whatever_the_order_of_registration(bool isModuleFirst)
    {
        var builder = WebApplication.CreateSlimBuilder();
        if (isModuleFirst)
            AddModule(builder);
        builder.AddModeratoMultiTenancy(tenants => tenants.UseClaim());
        if (!isModuleFirst)
            AddModule(builder);

        await using var app = builder.Build();

        Assert.IsType<DatabaseTenantCatalog>(app.Services.GetRequiredService<ITenantCatalog>());
    }

    [Fact]
    public void Its_migrations_run_on_the_Tenants_database() =>
        Assert.Equal(["Tenants"], new MigratorBuilder().AddTenants().Steps.Select(step => step.ConnectionStringName));

    private static void AddModule(WebApplicationBuilder builder) =>
        builder.AddTenantsModule(
            tenants => tenants.UseSqlServer(ConnectionString).CreatedByPlatformAdmins().ReserveOldSlugs());
}
