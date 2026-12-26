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
    /// <summary>Adds <see cref="IProblemFactory"/>, ASP.NET Core Problem Details, the exception handler (unexpected
    /// exception = 500) and data annotation validation of every contract type. A repeat call only applies
    /// <paramref name="configure"/>. Add
    /// <see cref="ProblemDetailsApplicationBuilderExtensions.UseModeratoProblemDetails"/> to the pipeline.</summary>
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

        services.AddScoped(_ => new AnnotationMessages());
        // Before AddValidation: the resolvers of a source generator are inserted in front, this one comes next.
        services.AddSingleton<IConfigureOptions<ValidationOptions>>(
            provider => new DataAnnotationsValidation(provider.GetService<IServiceProviderIsService>()));
        services.AddValidation();
        return services;
    }
}
