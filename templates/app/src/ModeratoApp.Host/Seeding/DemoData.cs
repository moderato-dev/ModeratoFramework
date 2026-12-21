namespace ModeratoApp.Host.Seeding;

public static class DemoData
{
    public const string Command = "seed";

    public static Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        return Task.CompletedTask;
    }
}
