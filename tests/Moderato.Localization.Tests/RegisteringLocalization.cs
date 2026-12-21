using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Moderato.Localization.Tests.Fixtures;

namespace Moderato.Localization.Tests;

public sealed class RegisteringLocalization
{
    [Fact]
    public void Each_module_registers_its_own_resources_explicitly()
    {
        // TestsMessages is generated for this assembly (Moderato.Localization.Tests), like BankingMessages for
        // Banking.Domain.Shared.
        using var provider = new ServiceCollection()
            .AddModeratoLocalization(
                options => options.AddResources(TestsMessages.Assembly, TestsMessages.GetParameters))
            .AddModeratoLocalization(options => options.BaseLanguage = "en")
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        var localizer = provider.GetRequiredService<IStringLocalizer<RegisteringLocalization>>();
        var errors = provider.GetRequiredService<DomainErrorLocalizer>();

        Assert.IsType<JsonStringLocalizerFactory>(provider.GetRequiredService<IStringLocalizerFactory>());
        Assert.False(localizer[TestsMessages.Keys.OverlayReplaced].ResourceNotFound);
        Assert.Equal(
            "At most 5 accounts; you have 6.",
            errors.Localize(
                new MaxAccountsReachedError(Actual: 6, Maximum: 5),
                CultureInfo.GetCultureInfo("en")).Detail);
    }

    [Fact]
    public void Registering_twice_keeps_one_factory()
    {
        var services = new ServiceCollection()
            .AddModeratoLocalization(options => options.AddResources(TestsMessages.Assembly))
            .AddModeratoLocalization(options => options.AddResources(TestsMessages.Assembly));

        Assert.Single(services, service => service.ServiceType == typeof(IStringLocalizerFactory));
        Assert.Single(services, service => service.ServiceType == typeof(DomainErrorLocalizer));
    }
}
