using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Moderato.AspNetCore.Mcp;

// A permission nobody declares fails the start, not the first list of tools.
internal sealed class McpEndpointCheck(
    IServiceProvider services,
    McpEndpoints endpoints
) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var policies = services.GetRequiredService<IAuthorizationPolicyProvider>();
        foreach (var endpoint in endpoints.All)
        {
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
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
