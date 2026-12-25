using Microsoft.Extensions.Hosting;
using Moderato.Migrations;
using Moderato.Modularity;
using Moderato.Modules.MailTemplates.Domain;
using Moderato.Modules.MailTemplates.Infrastructure;
using Moderato.Modules.MailTemplates.Tests.Fixtures;

namespace Moderato.Modules.MailTemplates.Tests;

public sealed class AddingTheMailTemplatesModule
{
    [Fact]
    public void It_migrates_in_the_MailTemplates_database() =>
        Assert.Equal(
            ["MailTemplates"],
            new MigratorBuilder().AddMailTemplates().Steps.Select(step => step.ConnectionStringName));

    [Fact]
    public void It_needs_a_database_and_the_languages()
    {
        var builder = Host.CreateEmptyApplicationBuilder(settings: null);

        var noDatabase = Assert.Throws<InvalidOperationException>(
            () => builder.AddMailTemplatesModule(texts => texts.UseLanguages("en")));
        var noLanguages = Assert.Throws<InvalidOperationException>(
            () => builder.AddMailTemplatesModule(texts => texts.UseSqlServerConnectionString("MailTemplates")));
        var noSettings = Assert.Throws<InvalidOperationException>(() => builder.AddModule<MailTemplatesModule>());

        Assert.Contains("UseSqlServerConnectionString", noDatabase.Message, StringComparison.Ordinal);
        Assert.Contains("UseLanguages", noLanguages.Message, StringComparison.Ordinal);
        Assert.Contains("AddMailTemplatesModule", noSettings.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_app_does_not_start_until_it_chose_who_may_change_every_mail()
    {
        var refused = await RefusedAsync(texts => texts.EditableBy<OrderPlaced>(MailTextEditors.None));

        Assert.Contains("shop.invoice, shop.security-notice", refused, StringComparison.Ordinal);
    }

    // The build starts the host without settings to write the OpenAPI document (ADR-0030).
    [Fact]
    public async Task The_app_starts_without_the_connection_string_of_the_module()
    {
        await using var app = await ShopApp.StartAsync(
            "Server=none",
            texts => texts.UseSqlServerConnectionString("Nowhere").OthersEditableBy(MailTextEditors.PlatformAdmin));

        Assert.NotNull(app.Services);
    }

    [Fact]
    public async Task An_app_without_tenants_has_no_tenant_admin_who_changes_a_mail()
    {
        var refused = await RefusedAsync(
            texts => texts.OthersEditableBy(MailTextEditors.PlatformAndTenantAdmin), hasTenants: false);

        Assert.Contains("no tenants", refused, StringComparison.Ordinal);
    }

    private static async Task<string> RefusedAsync(
        Action<MailTemplatesModuleBuilder> configure,
        bool hasTenants = true) =>
        (await Assert.ThrowsAsync<InvalidOperationException>(
            () => ShopApp.StartAsync("Server=none", configure, hasTenants: hasTenants))).Message;
}
