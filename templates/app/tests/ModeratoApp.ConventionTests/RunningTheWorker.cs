using Microsoft.Extensions.DependencyInjection;
using Moderato.Modularity;

namespace ModeratoApp.ConventionTests;

/// <summary>
/// The worker host (<c>src/ModeratoApp.Worker</c>) runs the same modules as the web host: a module missing there would leave its
/// Service Bus subscriptions without a consumer. Built only (validated container); nothing connects.
/// </summary>
public sealed class RunningTheWorker(AppHost web) : IClassFixture<AppHost>
{
    private const string Unused = "Server=unused;Database=unused;Integrated Security=true;TrustServerCertificate=true";

    [Fact]
    public void The_worker_installs_the_same_modules_as_the_web_host()
    {
        using var worker = Worker();

        Assert.Equal(Names(web.Services), Names(worker.Services));
    }

    private static Microsoft.Extensions.Hosting.IHost Worker()
    {
        // Command-line settings: the test output holds the web host's appsettings.json too.
        string[] args =
        [
            "--environment=Testing",
            "--Host:MessagingTransport=AzureServiceBus",
            "--Host:JobsAdapter=Hangfire",
            "--Moderato:Messaging:AzureServiceBus:ConnectionStringName=servicebus",
            "--ConnectionStrings:servicebus=Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;",
            $"--ConnectionStrings:Default={Unused}",
            $"--ConnectionStrings:Audit={Unused}",
            $"--ConnectionStrings:Jobs={Unused}",
        ];
        return ModeratoApp.Worker.Program.CreateBuilder(args).Build();
    }

    private static string[] Names(IServiceProvider services) =>
        [.. (services.GetService<IModuleRegistry>()?.Modules ?? []).Select(module => module.Name)];
}
