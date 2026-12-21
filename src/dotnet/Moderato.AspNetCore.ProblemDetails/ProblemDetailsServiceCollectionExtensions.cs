using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Validation;
using Moderato.AspNetCore.ProblemDetails.Validation;
using Moderato.Localization;

namespace Moderato.AspNetCore.ProblemDetails;

/// <summary>Registers Moderato Problem Details.</summary>
public static class ProblemDetailsServiceCollectionExtensions
{
    /// <summary>
    /// Adds <see cref="IProblemFactory"/> (singleton), ASP.NET Core Problem Details (<c>AddProblemDetails</c>, so
    /// <c>traceId</c>
    /// on every problem), the exception handler options (unexpected exception = 500,
    /// <see cref="BadHttpRequestException"/> keeps its status) and ASP.NET Core validation (<c>AddValidation</c>) with
    /// a data annotation resolver for every contract type. Translations: <c>AddModeratoLocalization</c> per module; the
    /// framework texts are registered here. A repeat call only applies <paramref name="configure"/>. Add the middleware
    /// with <see cref="ProblemDetailsApplicationBuilderExtensions.UseModeratoProblemDetails"/>.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configure">Sets the options, e.g. <c>o =&gt; o.ErrorTypeBaseUri =
    /// new("https://docs.example.com/errors/")</c>.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddModeratoProblemDetails(
        this IServiceCollection services,
        Action<ModeratoProblemDetailsOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var options = services.AddOptions<ModeratoProblemDetailsOptions>();
        if (configure is not null)
            options.Configure(configure);
        if (services.Any(service => service.ServiceType == typeof(IProblemFactory)))
            return services;

        services.AddModeratoLocalization(_ => { });
        services.AddSingleton<IProblemFactory>(provider => new ProblemFactory(
            provider.GetRequiredService<DomainErrorLocalizer>(),
            provider.GetRequiredService<IOptions<ModeratoProblemDetailsOptions>>()));

        services.AddProblemDetails();
        services.AddSingleton<IConfigureOptions<ProblemDetailsOptions>>(provider =>
            new ProblemDetailsCustomizer(
                provider.GetRequiredService<IOptions<ModeratoProblemDetailsOptions>>(),
                provider.GetService<IHostEnvironment>(),
                provider.GetRequiredService<JsonStringLocalizerFactory>(),
                provider.GetRequiredService<DomainErrorLocalizer>()));
        services.AddSingleton<IConfigureOptions<ExceptionHandlerOptions>>(_ => new ExceptionStatusCodes());

        // Before AddValidation: the resolvers of a source generator are inserted in front, this one comes next.
        services.AddSingleton<IConfigureOptions<ValidationOptions>>(
            provider => new DataAnnotationsValidation(provider.GetService<IServiceProviderIsService>()));
        services.AddValidation();
        return services;
    }
}
