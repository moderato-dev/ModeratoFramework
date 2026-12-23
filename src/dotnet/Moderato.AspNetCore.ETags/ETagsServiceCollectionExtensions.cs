using Microsoft.Extensions.DependencyInjection;
using Moderato.Localization;

namespace Moderato.AspNetCore.ETags;

/// <summary>Registers what the ETag package needs at runtime: the translations of its problems.</summary>
public static class ETagsServiceCollectionExtensions
{
    /// <summary>Registers the translations (en, nl, fr, de) of this package's problems as framework texts, for Moderato
    /// Problem Details (<c>AddModeratoProblemDetails</c>). Idempotent.</summary>
    /// <param name="services">The services.</param>
    public static IServiceCollection AddModeratoETags(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.Configure<ModeratoLocalizationOptions>(
            options => options.AddFrameworkResources(typeof(ETagProblemCodes).Assembly, ETagMessages.GetParameters));
        return services;
    }
}
