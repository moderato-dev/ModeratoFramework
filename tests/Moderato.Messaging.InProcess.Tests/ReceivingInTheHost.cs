using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Moderato.Messaging.InProcess.Tests;

/// <summary>
/// The in-process transport delivers inside the sending host: that host always runs its subscriptions.
/// </summary>
public sealed class ReceivingInTheHost
{
    [Fact]
    public void The_host_receives_its_own_subscriptions()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.AddModeratoMessaging(m => m.UseInProcess());
        using var host = builder.Build();

        Assert.True(host.Services.GetRequiredService<MessageReceiving>().IsEnabled);
    }
}
