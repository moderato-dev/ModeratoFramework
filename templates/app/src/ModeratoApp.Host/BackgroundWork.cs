namespace ModeratoApp.Host;

/// <summary>Where the web host's subscriptions and jobs run (<see cref="WebHostOptions.BackgroundWork"/>).</summary>
public enum BackgroundWork
{
    /// <summary>In the web host (default).</summary>
    InProcess,

    /// <summary>
    /// In the worker host (<c>dotnet new moderato-app --worker</c>), which registers its own modules; the web host only sends and
    /// enqueues. Needs Azure Service Bus and Hangfire (outside Development and Testing, <c>AppModules.cs</c>): the in-process adapters
    /// cannot cross processes.
    /// </summary>
    Worker,
}
