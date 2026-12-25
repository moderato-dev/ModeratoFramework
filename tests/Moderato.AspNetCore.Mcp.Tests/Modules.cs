using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;
using Moderato.AspNetCore.Endpoints;
using Moderato.Context;
using Moderato.Modularity;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.AspNetCore.Mcp.Tests;

internal static class Permissions
{
    public const string AccountsRead = "banking.accounts.read";
    public const string AccountsClose = "banking.accounts.close";
    public const string TicketsRead = "support.tickets.read";
}

internal sealed class BankingModule : IModule, IModuleWithMcp
{
    public string Name => "banking";

    public void Install(IServiceCollection services, IConfiguration configuration) =>
        services.AddPermissions(Permissions.AccountsRead, Permissions.AccountsClose);

    public void AddMcp(McpModuleBuilder mcp) => mcp.AddTools<AccountTools>().AddResources<AccountDocuments>();
}

internal sealed class SupportModule : IModule, IModuleWithMcp
{
    public string Name => "support";

    public void Install(IServiceCollection services, IConfiguration configuration) =>
        services.AddPermissions(Permissions.TicketsRead);

    public void AddMcp(McpModuleBuilder mcp) => mcp.AddTools<TicketTools>();
}

[McpServerToolType]
public sealed class AccountTools(
    ICurrentUser user,
    ICurrentOrigin origin,
    ITenantContext tenant
)
{
    [McpServerTool]
    [Authorize(Policy = Permissions.AccountsRead)]
    public string FindAccounts() =>
        $"{user.UserId} over {origin.Origin.Channel} in {tenant.TenantId}";

    [McpServerTool]
    [Authorize(Policy = Permissions.AccountsClose)]
    public static string CloseAccount() => "closed";
}

[McpServerResourceType]
public sealed class AccountDocuments
{
    [McpServerResource(UriTemplate = "accounts://terms", MimeType = "text/markdown")]
    [Authorize(Policy = Permissions.AccountsRead)]
    public static string Terms() => "# Terms";
}

[McpServerToolType]
public sealed class TicketTools
{
    [McpServerTool]
    [Authorize(Policy = Permissions.TicketsRead)]
    public static string FindTickets() => "tickets";
}
