using Microsoft.Extensions.DependencyInjection;
using Moderato.Http;
using Payments.Domain.Payments;

namespace Payments.Infrastructure.FakePsp;

/// <summary>Registers the integration: explicit, no scanning.</summary>
public static class FakePspServiceCollectionExtensions
{
    /// <summary>
    /// Adds <see cref="FakePspClient"/> with the Moderato HTTP pipeline as the module's <see cref="IPaymentProvider"/>,
    /// and its settings (<see cref="FakePspOptions.Section"/>), validated when first read (the webhook): not at start,
    /// because the build-time OpenAPI run starts the host without secrets.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddFakePsp(this IServiceCollection services)
    {
        services.AddOptions<FakePspOptions>().BindConfiguration(FakePspOptions.Section)
            .Validate(
                options => options.WebhookSecret.Length >= 16,
                $"{FakePspOptions.Section}:{nameof(FakePspOptions.WebhookSecret)} is required (at least 16 "
                + "characters).")
            .Validate(
                options => options.SignatureTolerance > TimeSpan.Zero
                    && options.SignatureTolerance <= TimeSpan.FromHours(
                    1),
                $"{FakePspOptions.Section}:{nameof(FakePspOptions.SignatureTolerance)} is between 0 and 1 hour.");
        services.AddModeratoHttpClient<FakePspClient>(FakePspClient.ClientName);
        services.AddScoped<IPaymentProvider>(provider => provider.GetRequiredService<FakePspClient>());
        return services;
    }
}
