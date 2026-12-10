using Microsoft.Extensions.DependencyInjection;
using Moderato.Localization;

namespace Moderato.AspNetCore.ETags;

/// <summary>Registers what the ETag package needs at runtime: the translations of its problems.</summary>
public static class ETagsServiceCollectionExtensions
{
    /// <summary>
    /// Registers the package's translations (en, nl, fr, de) of <see cref="ETagProblemCodes"/>, <c>patch.conflict</c>,
    /// <c>patch.invalid</c> and <c>concurrency.stale-version</c> with their parameters. Used when the app registers Moderato
    /// Problem Details (<c>AddModeratoProblemDetails</c>); otherwise the problems keep their English <c>detail</c>. Idempotent.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddModeratoETags(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.Configure<ModeratoLocalizationOptions>(options => options.AddResources(typeof(ETagProblemCodes).Assembly, ETagMessages.GetParameters));
        return services;
    }
}
