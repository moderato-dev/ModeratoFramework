using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Mcp;
using Moderato.Modularity;
using Moderato.ServiceDefaults;
using Ticketing.Host.SigningUp;

namespace Ticketing.Host.Setup;

public static class TicketingModules
{
    public static IHostApplicationBuilder AddTicketingModules(this IHostApplicationBuilder builder)
    {
        // Shared with tools/FakePsp, which signs the webhooks with it: generated in Development (user secrets).
        builder.AddModeratoSharedSecret(HostSettings.FakePspWebhookSecretKey);
        // Every module this project references (src/*/*.Module), generated at compile time: AppModules.g.cs.
        builder.AddReferencedModules();
        builder.Services.AddScoped<SignUpOrganisationHandler>();
        return builder;
    }

    public static WebApplication MapTicketing(this WebApplication app)
    {
        app.MapModeratoMcp(HostSettings.McpEndpoint, mcp => mcp.AddModules());
        SignUpEndpoint.Map(app.MapGroup("/api").RequireBffCsrfHeader());
        return app;
    }
}
