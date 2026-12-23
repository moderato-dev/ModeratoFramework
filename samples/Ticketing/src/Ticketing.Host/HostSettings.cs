using Payments.Infrastructure.FakePsp;

namespace Ticketing.Host;

public static class HostSettings
{
    public const string ConnectionStringsSection = "ConnectionStrings";
    public const string AuditConnectionStringName = "Audit";
    public const string JobsConnectionStringName = "Jobs";
    public const string DefaultConnectionStringName = "Default";

    public static readonly string FakePspWebhookSecretKey = ConfigurationPath.Combine(
        FakePspOptions.Section,
        nameof(FakePspOptions.WebhookSecret));

    public static string ConnectionString(IConfiguration configuration, string name)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return configuration.GetConnectionString(name) ?? configuration.GetConnectionString(DefaultConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Connection string '{name}' (or '{DefaultConnectionStringName}') is missing.");
    }

    public static readonly string[] Cultures = ["en", "nl"];
}
