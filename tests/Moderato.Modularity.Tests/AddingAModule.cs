using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Moderato.Modularity.Tests;

public sealed class AddingAModule
{
    private sealed class BankingService(
        string greeting
    )
    {
        public string Greeting { get; } = greeting;
    }

    private sealed class ReservationsService;

    private sealed class BankingModule : IModule
    {
        public string Name => "banking";

        public void Install(IServiceCollection services, IConfiguration configuration) =>
            services.AddSingleton(new BankingService(configuration["Banking:Greeting"] ?? "none"));
    }

    private sealed class ReservationsModule : IModule
    {
        public string Name => "reservations";

        public void Install(IServiceCollection services, IConfiguration configuration) =>
            services.AddSingleton(new ReservationsService());
    }

    private sealed class OtherBankingModule : IModule
    {
        public string Name => "banking";

        public void Install(IServiceCollection services, IConfiguration configuration)
        {
        }
    }

    private sealed class BadlyNamedModule : IModule
    {
        public string Name => "Banking-Module";

        public void Install(IServiceCollection services, IConfiguration configuration)
        {
        }
    }

    private static HostApplicationBuilder NewBuilder() =>
        Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());

    [Fact]
    public void Installs_the_module_services_with_the_host_configuration()
    {
        var builder = NewBuilder();
        builder.Configuration.AddInMemoryCollection([new("Banking:Greeting", "hello")]);

        builder.AddModule<BankingModule>();

        using var host = builder.Build();
        Assert.Equal("hello", host.Services.GetRequiredService<BankingService>().Greeting);
    }

    [Fact]
    public void Registers_the_installed_modules_in_the_order_they_are_added()
    {
        var builder = NewBuilder();

        builder.AddModule<ReservationsModule>().AddModule<BankingModule>();

        using var host = builder.Build();
        Assert.Collection(host.Services.GetRequiredService<IModuleRegistry>().Modules,
            module => Assert.IsType<ReservationsModule>(module),
            module => Assert.IsType<BankingModule>(module));
    }

    [Fact]
    public void Exposes_the_registry_while_the_host_is_being_built()
    {
        var builder = NewBuilder();
        builder.AddModule<BankingModule>();

        var registry = builder.GetModuleRegistry();

        Assert.Equal("banking", Assert.Single(registry.Modules).Name);
    }

    [Fact]
    public void Has_an_empty_registry_before_any_module_is_added() =>
        Assert.Empty(NewBuilder().GetModuleRegistry().Modules);

    [Fact]
    public void Rejects_a_module_added_twice()
    {
        var builder = NewBuilder();
        builder.AddModule<BankingModule>();

        var error = Assert.Throws<InvalidOperationException>(() => builder.AddModule<BankingModule>());

        Assert.Contains("banking", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_a_second_module_with_the_same_name()
    {
        var builder = NewBuilder();
        builder.AddModule<BankingModule>();

        Assert.Throws<InvalidOperationException>(() => builder.AddModule<OtherBankingModule>());
    }

    [Fact]
    public void Installs_nothing_of_a_rejected_module()
    {
        var builder = NewBuilder();
        builder.AddModule<BankingModule>();
        var registrations = builder.Services.Count;

        Assert.Throws<InvalidOperationException>(() => builder.AddModule<BankingModule>());

        Assert.Equal(registrations, builder.Services.Count);
    }

    [Theory]
    [InlineData("banking")]
    [InlineData("customerCare")]
    [InlineData("crm2")]
    public void Accepts_a_camel_case_name(string name) => Assert.True(ModuleName.IsValid(name));

    [Theory]
    [InlineData("")]
    [InlineData("Banking")]
    [InlineData("customer-care")]
    [InlineData("customer_care")]
    [InlineData("2crm")]
    [InlineData("banking\n")]
    public void Rejects_a_name_that_is_not_camel_case(string name) => Assert.False(ModuleName.IsValid(name));

    [Fact]
    public void Rejects_a_module_whose_name_is_not_camel_case() =>
        Assert.Throws<InvalidOperationException>(() => NewBuilder().AddModule<BadlyNamedModule>());
}
