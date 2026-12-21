using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Validation;

namespace Moderato.AspNetCore.ProblemDetails.Tests;

/// <summary><c>AddModeratoProblemDetails</c>: what it registers.</summary>
public sealed class RegisteringProblemDetails
{
    [Fact]
    public void Registers_one_factory_for_the_app()
    {
        using var provider = Build(services => services.AddModeratoProblemDetails().AddModeratoProblemDetails());

        Assert.Same(provider.GetRequiredService<IProblemFactory>(), provider.GetRequiredService<IProblemFactory>());
        Assert.Single(provider.GetServices<IProblemFactory>());
    }

    [Fact]
    public void Registers_the_ASP_NET_Core_problem_details_service()
    {
        using var provider = Build(services => services.AddModeratoProblemDetails());

        Assert.NotNull(provider.GetService<IProblemDetailsService>());
    }

    [Fact]
    public void Adds_validation_once()
    {
        using var once = Build(services => services.AddModeratoProblemDetails());
        using var twice = Build(services => services.AddModeratoProblemDetails().AddModeratoProblemDetails());

        Assert.Equal(Resolvers(once).Count, Resolvers(twice).Count);
        Assert.NotEmpty(Resolvers(once));
    }

    [Fact]
    public void Options_are_set_by_the_callback()
    {
        using var provider = Build(
            services => services.AddModeratoProblemDetails(
                options => options.ErrorTypeBaseUri = new Uri("https://errors.example.com/")));

        Assert.Equal(
            new Uri("https://errors.example.com/"),
            provider.GetRequiredService<IOptions<ModeratoProblemDetailsOptions>>().Value.ErrorTypeBaseUri);
    }

    private static IList<IValidatableInfoResolver> Resolvers(ServiceProvider provider) =>
        provider.GetRequiredService<IOptions<ValidationOptions>>().Value.Resolvers;

    private static ServiceProvider Build(Action<IServiceCollection> configure)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        configure(services);
        return services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }
}
