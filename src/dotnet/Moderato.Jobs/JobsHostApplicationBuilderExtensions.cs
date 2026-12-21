using Microsoft.Extensions.Hosting;

namespace Moderato.Jobs;

/// <summary>Adds the job runtime to a host.</summary>
public static class JobsHostApplicationBuilderExtensions
{
    /// <summary>
    /// Adds the job runtime and its one adapter: <c>builder.AddModeratoJobs(j => j.UseInMemory())</c>. See
    /// <see cref="JobsServiceCollectionExtensions.AddModeratoJobs"/>.
    /// </summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="configure">Chooses the adapter; optionally the default retry policy, jitter source and JSON
    /// options.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static IHostApplicationBuilder AddModeratoJobs(
        this IHostApplicationBuilder builder,
        Action<ModeratoJobsBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddModeratoJobs(configure);
        return builder;
    }
}
