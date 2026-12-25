using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Moderato.ServiceDefaults;

namespace ModeratoApp.Worker;

// Answers GET /health/live and /health/ready (the web host's paths) on a TCP port for the Container Apps probes.
// Runs only when Worker:HealthPort is set (0 = any free port, tests); the body is the status only.
public sealed class WorkerHealthProbe(
    HealthCheckService health,
    int port
) : BackgroundService
{
    public const string PortSetting = "Worker:HealthPort";

    private TcpListener? listener;

    public override void Dispose()
    {
        listener?.Dispose();
        base.Dispose();
    }

    // The port in use, once started.
    public int Port => ((IPEndPoint)listener!.LocalEndpoint).Port;

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        listener = new TcpListener(IPAddress.Any, port);
        listener.Start();
        return base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var listener = this.listener!;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var client = await listener.AcceptTcpClientAsync(stoppingToken);
                _ = Answer(client, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            listener.Stop();
        }
    }

    private async Task Answer(TcpClient client, CancellationToken cancellationToken)
    {
        using var _ = client;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            var requestLine = await reader.ReadLineAsync(timeout.Token) ?? "";
            var path = requestLine.Split(' ').ElementAtOrDefault(1);
            var status = path switch
            {
                ModeratoHealth.LivePath => HealthStatus.Healthy,
                ModeratoHealth.ReadyPath => (await health.CheckHealthAsync(
                    check => check.Tags.Contains(ModeratoHealth.ReadyTag), timeout.Token)).Status,
                _ => (HealthStatus?)null,
            };
            var (code, body) = status switch
            {
                null => (404, "Not Found"),
                HealthStatus.Unhealthy => (503, nameof(HealthStatus.Unhealthy)),
                var s => (200, s.ToString()!),
            };
            var response = $"HTTP/1.1 {code} {body}\r\nContent-Type: text/plain\r\n"
                + $"Content-Length: {body.Length}\r\nConnection: close\r\n\r\n{body}";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(response), timeout.Token);
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException or SocketException)
        {
            // A probe that hung up or timed out: the next one asks again.
        }
    }
}
