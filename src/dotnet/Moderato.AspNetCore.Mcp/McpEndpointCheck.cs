using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.Auditing.Abstractions;

namespace Moderato.AspNetCore.Mcp;

// A permission nobody declares, or a call nobody would audit, fails the start, not the first call.
internal sealed partial class McpEndpointCheck(
    IServiceProvider services,
    McpEndpoints endpoints,
    IOptions<ModeratoMcpOptions> options,
    ILogger<McpEndpointCheck> logger
) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var policies = services.GetRequiredService<IAuthorizationPolicyProvider>();
        foreach (var endpoint in endpoints.All)
        {
            if (!endpoint.Primitives.Any())
                LogNothingOffered(endpoint.Pattern);

            foreach (var primitive in endpoint.Primitives)
            {
                foreach (var policy in primitive.Metadata.OfType<IAuthorizeData>().Select(data => data.Policy))
                {
                    if (!string.IsNullOrWhiteSpace(policy) && await policies.GetPolicyAsync(policy) is null)
                    {
                        throw new InvalidOperationException(
                            $"'{primitive.Id}' on the MCP endpoint '{endpoint.Pattern}' asks for the permission "
                            + $"'{policy}', which no module declares (AddPermissions).");
                    }
                }
            }
        }

        RequireAudit();
    }

    private void RequireAudit()
    {
        var known = services.GetRequiredService<IServiceProviderIsKeyedService>();
        var unaudited = endpoints.All.SelectMany(endpoint => endpoint.Modules.Values)
            .FirstOrDefault(module =>
                options.Value.IsAudited(module) && !known.IsKeyedService(typeof(IAuditRecorder), module));
        if (unaudited is not null)
        {
            throw new InvalidOperationException(
                $"Module '{unaudited}' has tools for AI clients, but no audit to record their calls in: add "
                + "UseEntityFrameworkAuditing(...) to the module, or choose "
                + $"AddModeratoMcp(mcp => mcp.WithoutAudit(\"{unaudited}\")).");
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The MCP endpoint '{Endpoint}' offers nothing yet: no module names tools (IModuleWithMcp).")]
    private partial void LogNothingOffered(string endpoint);

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
