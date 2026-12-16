using ModeratoApp.Composition;

namespace ModeratoApp.ConventionTests;

/// <summary>
/// <see cref="HostSettings.BackgroundWork"/>: subscriptions and jobs run in the web host (default) or in the worker host; a worker
/// needs the adapters that cross processes.
/// </summary>
public sealed class PlacingTheBackgroundWork
{
    [Fact]
    public void A_web_host_with_a_worker_but_the_in_process_adapters_does_not_start()
    {
        using var host = new AppHost().WithSetting(HostSettings.BackgroundWork, "Worker");

        var failure = Assert.ThrowsAny<Exception>(() => host.Services);

        Assert.Contains("AzureServiceBus", Flatten(failure), StringComparison.Ordinal);
    }

    private static string Flatten(Exception exception) =>
        exception.InnerException is null ? exception.Message : exception.Message + " " + Flatten(exception.InnerException);
}
