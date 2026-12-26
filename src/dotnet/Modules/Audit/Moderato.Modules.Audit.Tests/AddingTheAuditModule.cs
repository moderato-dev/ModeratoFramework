using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.Auditing.Primitives;
using Moderato.Messaging;
using Moderato.Modularity;
using Moderato.Modules.Audit.Contracts;
using Moderato.Modules.Audit.Infrastructure.Database;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Moderato.Modules.Audit.Tests;

public sealed class AddingTheAuditModule
{
    private const string ConnectionString = "Server=unused;Database=unused;Integrated Security=true";

    [Fact]
    public void Installs_a_module_named_audit()
    {
        var builder = Builder();

        builder.AddAuditModule(audit => audit.AuditedModules("banking").UseSqlServer(ConnectionString));

        var module = Assert.Single(builder.GetModuleRegistry().Modules);
        Assert.Equal(("audit", typeof(AuditModule)), (module.Name, module.GetType()));
    }

    [Fact]
    public void Subscribes_to_the_audit_records_of_each_listed_module()
    {
        var builder = Builder();

        builder.AddAuditModule(audit => audit.AuditedModules("banking", "payments").UseSqlServer(ConnectionString));

        using var services = builder.Services.BuildServiceProvider();
        var subscriptions = services.GetRequiredService<IMessagingRegistry>().Subscriptions;
        Assert.Equal(
            [
                ("audit.banking.audit-recorded.v1", "banking.audit-recorded.v1"),
                ("audit.payments.audit-recorded.v1", "payments.audit-recorded.v1")
            ],
            subscriptions.Select(s => (s.Name, s.MessageType)));
        Assert.All(subscriptions, s => Assert.Equal(typeof(AuditRecordedIntegrationEvent), s.EventType));
    }

    [Fact]
    public void Keeps_its_inbox_in_its_own_database()
    {
        var builder = Builder();

        builder.AddAuditModule(audit => audit.AuditedModules("banking").UseSqlServer(ConnectionString));

        using var services = builder.Services.BuildServiceProvider();
        Assert.True(
            services.GetRequiredService<IServiceProviderIsKeyedService>().IsKeyedService(
                typeof(IInboxStore),
                AuditModule.ModuleName));
    }

    [Fact]
    public void Every_string_column_has_a_length_or_an_explicit_column_type()
    {
        var builder = Builder();

        builder.AddAuditModule(audit => audit.AuditedModules("banking").UseSqlServer(ConnectionString));

        using var services = builder.Services.BuildServiceProvider();
        SchemaAssert.EveryStringColumnHasALength<AuditDbContext>(services);
    }

    [Fact]
    public void Declares_a_right_for_the_changes_and_one_for_the_reads_of_every_module()
    {
        var builder = Builder();

        builder.AddAuditModule(audit => audit.AuditedModules("banking").UseSqlServer(ConnectionString));

        using var services = builder.Services.BuildServiceProvider();
        var policies = services.GetRequiredService<IOptions<AuthorizationOptions>>().Value;
        Assert.NotNull(policies.GetPolicy("banking.audit.read-changes"));
        Assert.NotNull(policies.GetPolicy("banking.audit.read-views"));
        Assert.NotNull(policies.GetPolicy(AuditPermissions.SecurityRead));
        Assert.Null(policies.GetPolicy(AuditPermissions.PlatformSecurityRead));
    }

    [Fact]
    public void A_host_without_modules_yet_adds_it_auditing_nothing()
    {
        var builder = Builder();

        builder.AddAuditModule(audit => audit.UseSqlServer(ConnectionString));

        using var services = builder.Services.BuildServiceProvider();
        Assert.Empty(services.GetRequiredService<IMessagingRegistry>().Subscriptions);
        Assert.Equal("audit", Assert.Single(builder.GetModuleRegistry().Modules).Name);
    }

    [Fact]
    public void Needs_a_database()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => Builder().AddAuditModule(audit => audit.AuditedModules("banking")));

        Assert.Contains("UseSqlServer", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Banking")]
    [InlineData("customer-care")]
    [InlineData("")]
    public void Refuses_a_name_that_is_not_a_module_name(string module) =>
        Assert.Throws<ArgumentException>(() => Builder().AddAuditModule(audit => audit.AuditedModules(module)));

    [Fact]
    public void Refuses_to_audit_itself() =>
        Assert.Throws<ArgumentException>(() => Builder().AddAuditModule(audit => audit.AuditedModules("audit")));

    [Fact]
    public void Refuses_a_module_listed_twice() =>
        Assert.Throws<ArgumentException>(
            () => Builder().AddAuditModule(audit => audit.AuditedModules("banking").AuditedModules("banking")));

    [Fact]
    public void Added_without_its_settings_it_names_the_way_to_add_it()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Builder().AddModule<AuditModule>());

        Assert.Contains("AddAuditModule", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_database_can_be_named_and_is_read_when_first_used()
    {
        var builder = Builder();

        builder.AddAuditModule(audit => audit.AuditedModules("banking").UseSqlServerConnectionString("Audit"));
        builder.Configuration["ConnectionStrings:Audit"] = ConnectionString;

        using var services = builder.Services.BuildServiceProvider();
        using var scope = services.CreateScope();
        Assert.Contains(
            "Initial Catalog=unused",
            scope.ServiceProvider.GetRequiredService<AuditDbContext>().Database.GetConnectionString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_named_database_missing_from_configuration_fails_when_first_used_naming_it()
    {
        var builder = Builder();
        builder.AddAuditModule(audit => audit.AuditedModules("banking").UseSqlServerConnectionString("Audit"));

        using var services = builder.Services.BuildServiceProvider();
        using var scope = services.CreateScope();
        var exception = Assert.Throws<InvalidOperationException>(
            () => scope.ServiceProvider.GetRequiredService<AuditDbContext>());

        Assert.Contains("'Audit'", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Default")]
    [InlineData("Default", "Audit")]
    public void The_named_database_falls_back_to_the_fallback_name_when_it_has_no_setting(params string[] configured)
    {
        var builder = Builder();
        foreach (var name in configured)
            builder.Configuration[$"ConnectionStrings:{name}"] = $"Server=unused;Database={name}";

        builder.AddAuditModule(audit => audit.AuditedModules("banking").UseSqlServerConnectionString(
            "Audit",
            fallbackName: "Default"));

        using var services = builder.Services.BuildServiceProvider();
        using var scope = services.CreateScope();
        Assert.Contains(
            $"Initial Catalog={configured[^1]}",
            scope.ServiceProvider.GetRequiredService<AuditDbContext>().Database.GetConnectionString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_named_database_and_its_fallback_both_missing_fails_naming_both()
    {
        var builder = Builder();
        builder.AddAuditModule(audit => audit.AuditedModules("banking").UseSqlServerConnectionString(
            "Audit",
            fallbackName: "Default"));

        using var services = builder.Services.BuildServiceProvider();
        using var scope = services.CreateScope();
        var exception = Assert.Throws<InvalidOperationException>(
            () => scope.ServiceProvider.GetRequiredService<AuditDbContext>());

        Assert.Contains("'Audit' (or 'Default')", exception.Message, StringComparison.Ordinal);
    }

    private static HostApplicationBuilder Builder() =>
        Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
}
