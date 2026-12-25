using Microsoft.Extensions.DependencyInjection;
using Moderato.Http;
using Payments.Domain.Payments;

namespace Payments.Infrastructure.FakePsp;

public static class FakePspServiceCollectionExtensions
{
    public static IServiceCollection AddFakePsp(this IServiceCollection services)
    {
        services.AddOptions<FakePspOptions>().BindConfiguration(FakePspOptions.Section)
            .Validate(
                options => options.WebhookSecret.Length >= 16,
                $"{FakePspOptions.Section}:{nameof(FakePspOptions.WebhookSecret)} is required (at least 16 "
                + "characters).")
            .Validate(
                options => options.HasReturnUrl,
                $"{FakePspOptions.Section}:{nameof(FakePspOptions.ReturnUrl)} is required: the order page of the app, "
                + $"with {FakePspOptions.OrderIdPlaceholder}.")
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
