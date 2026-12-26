using Microsoft.Extensions.Hosting;
using Moderato.Migrations;
using Moderato.Modularity;
using Moderato.Modules.NotificationTemplates.Domain;
using Moderato.Modules.NotificationTemplates.Infrastructure;
using Moderato.Modules.NotificationTemplates.Tests.Fixtures;

namespace Moderato.Modules.NotificationTemplates.Tests;

public sealed class AddingTheNotificationTemplatesModule
{
    [Fact]
    public void It_migrates_in_the_NotificationTemplates_database() =>
        Assert.Equal(
            ["NotificationTemplates"],
            new MigratorBuilder().AddNotificationTemplates().Steps.Select(step => step.ConnectionStringName));

    [Fact]
    public void It_needs_a_database_and_the_languages()
    {
        var builder = Host.CreateEmptyApplicationBuilder(settings: null);

        var noDatabase = Assert.Throws<InvalidOperationException>(
            () => builder.AddNotificationTemplatesModule(texts => texts.UseLanguages("en")));
        var noLanguages = Assert.Throws<InvalidOperationException>(
            () => builder.AddNotificationTemplatesModule(
                texts => texts.UseSqlServerConnectionString("NotificationTemplates")));
        var noSettings = Assert.Throws<InvalidOperationException>(
            () => builder.AddModule<NotificationTemplatesModule>());

        Assert.Contains("UseSqlServerConnectionString", noDatabase.Message, StringComparison.Ordinal);
        Assert.Contains("UseLanguages", noLanguages.Message, StringComparison.Ordinal);
        Assert.Contains("AddNotificationTemplatesModule", noSettings.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_app_does_not_start_until_it_chose_who_may_change_every_mail()
    {
        var refused = await RefusedAsync(texts => texts.EditableBy<TicketAssigned>(TemplateTextEditors.None));

        Assert.Contains("shop.invoice, shop.security-notice", refused, StringComparison.Ordinal);
    }

    // The build starts the host without settings to write the OpenAPI document (ADR-0030).
    [Fact]
    public async Task The_app_starts_without_the_connection_string_of_the_module()
    {
        await using var app = await ShopApp.StartAsync(
            "Server=none",
            texts => texts.UseSqlServerConnectionString("Nowhere").OthersEditableBy(TemplateTextEditors.PlatformAdmin));

        Assert.NotNull(app.Services);
    }

    [Fact]
    public async Task An_app_without_tenants_has_no_tenant_admin_who_changes_a_mail()
    {
        var refused = await RefusedAsync(
            texts => texts.OthersEditableBy(TemplateTextEditors.PlatformAndTenantAdmin), hasTenants: false);

        Assert.Contains("no tenants", refused, StringComparison.Ordinal);
    }

    private static async Task<string> RefusedAsync(
        Action<NotificationTemplatesModuleBuilder> configure,
        bool hasTenants = true) =>
        (await Assert.ThrowsAsync<InvalidOperationException>(
            () => ShopApp.StartAsync("Server=none", configure, hasTenants: hasTenants))).Message;
}
