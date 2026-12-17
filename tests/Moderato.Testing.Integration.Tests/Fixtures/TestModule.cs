using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modularity;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Testing.Integration.Tests.Fixtures;

/// <summary>A module without an app: its own endpoints, an outbound client and a clock reader.</summary>
public sealed class TestModule : IModule, IModuleWithEndpoints
{
    public const string PartnerClient = "test-module-partner";

    public string Name => "testModule";

    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpClient(PartnerClient, client => client.BaseAddress = new Uri("https://partner.example.com/"));
        services.AddSingleton<StopRecorder>();
        services.AddHostedService<RecordingHostedService>();
    }

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet("/who", (ITenantContext tenant, HttpContext http) =>
            $"{http.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value}@{tenant.TenantId}").RequireAuthorization();
        app.MapGet("/time", (TimeProvider time) => time.GetUtcNow());
    }
}

/// <summary>Tells whether the host stopped its hosted services.</summary>
public sealed class StopRecorder
{
    public bool IsStopped { get; set; }
}

public sealed class RecordingHostedService(StopRecorder recorder) : Microsoft.Extensions.Hosting.IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken)
    {
        recorder.IsStopped = true;
        return Task.CompletedTask;
    }
}

/// <summary>A second module for a subset host.</summary>
public sealed class OtherTestModule : IModule, IModuleWithEndpoints
{
    public string Name => "otherTestModule";

    public void Install(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder app) => app.MapGet("/ping", () => "pong");
}

/// <summary>A port only the app's host would give.</summary>
public interface IMissingPort
{
    void Ping();
}

/// <summary>A module that needs a service no host gives.</summary>
public sealed class NeedyModule : IModule
{
    public string Name => "needy";

    public void Install(IServiceCollection services, IConfiguration configuration) =>
        services.AddScoped<NeedsPort>();
}

public sealed class NeedsPort(IMissingPort port)
{
    public IMissingPort Port { get; } = port;
}
