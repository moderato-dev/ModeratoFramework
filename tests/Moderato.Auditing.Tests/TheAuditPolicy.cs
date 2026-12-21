using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Primitives;

namespace Moderato.Auditing.Tests;

public sealed class TheAuditPolicy
{
    private static IAuditPolicy Build(Action<IServiceCollection> configure)
    {
        var services = new ServiceCollection().AddModeratoAuditing();
        configure(services);
        return services.BuildServiceProvider().GetRequiredService<IAuditPolicy>();
    }

    private static readonly Action<IServiceCollection> Banking = services => services
        .AddAuditPolicy("banking", AuditLevel.Basic, banking => banking
            .Entity("account", AuditLevel.Full, account => account
                .ExcludeValue("iban")
                .Ignore("lastSeenAt"))
            .Entity("statement", AuditLevel.Reads));

    [Fact]
    public void Audits_an_unconfigured_module_at_basic_level() =>
        Assert.Equal(AuditLevel.Basic, Build(Banking).GetLevel("crm", "contact"));

    [Fact]
    public void Audits_an_unconfigured_entity_at_its_module_level() =>
        Assert.Equal(AuditLevel.Basic, Build(Banking).GetLevel("banking", "customer"));

    [Theory]
    [InlineData("account", AuditLevel.Full)]
    [InlineData("statement", AuditLevel.Reads)]
    public void Audits_a_configured_entity_at_its_own_level(string entityType, AuditLevel level) =>
        Assert.Equal(level, Build(Banking).GetLevel("banking", entityType));

    [Fact]
    public void Can_switch_a_module_off() =>
        Assert.Equal(
            AuditLevel.Off,
            Build(s => s.AddAuditPolicy("telemetry", AuditLevel.Off)).GetLevel("telemetry", "ping"));

    [Fact]
    public void Records_an_unconfigured_field() =>
        Assert.Equal(AuditFieldMode.Recorded, Build(Banking).GetFieldMode("banking", "account", "name"));

    [Fact]
    public void Excludes_the_value_of_a_personal_data_field() =>
        Assert.Equal(AuditFieldMode.ValueExcluded, Build(Banking).GetFieldMode("banking", "account", "iban"));

    [Fact]
    public void Ignores_a_technical_field() =>
        Assert.Equal(AuditFieldMode.Ignored, Build(Banking).GetFieldMode("banking", "account", "lastSeenAt"));

    [Fact]
    public void Combines_the_policies_of_all_modules()
    {
        var policy = Build(s =>
        {
            Banking(s);
            s.AddAuditPolicy("reservations", AuditLevel.Full);
        });

        Assert.Equal(
            (AuditLevel.Full, AuditLevel.Full),
            (policy.GetLevel("banking", "account"), policy.GetLevel("reservations", "booking")));
    }

    [Fact]
    public void Rejects_a_module_configured_twice()
    {
        var services = new ServiceCollection().AddAuditPolicy("banking", AuditLevel.Basic);

        Assert.Throws<InvalidOperationException>(() => services.AddAuditPolicy("banking", AuditLevel.Full));
    }

    [Fact]
    public void Rejects_an_entity_configured_twice() =>
        Assert.Throws<ArgumentException>(() => new ServiceCollection().AddAuditPolicy(
            "banking",
            AuditLevel.Basic,
            banking => banking
                .Entity("account", AuditLevel.Full)
                .Entity("account", AuditLevel.Basic)));

    [Fact]
    public void Rejects_a_field_configured_twice() =>
        Assert.Throws<ArgumentException>(() => new ServiceCollection().AddAuditPolicy(
            "banking",
            AuditLevel.Basic,
            banking => banking
                .Entity("account", AuditLevel.Full, account => account.ExcludeValue("iban").Ignore("iban"))));

    [Fact]
    public void Rejects_an_empty_name() =>
        Assert.Throws<ArgumentException>(() => new ServiceCollection().AddAuditPolicy(" ", AuditLevel.Basic));
}
