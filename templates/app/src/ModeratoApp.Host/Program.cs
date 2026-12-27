#if (aiClients)
using ModeratoApp.Host;
#endif
using ModeratoApp.Host.Seeding;
using ModeratoApp.Host.Setup;
#if (aiClients)
using Moderato.AspNetCore.Mcp;
#endif
using Moderato.Hosting;

var builder = WebApplication.CreateBuilder(args);

builder.AddPlatform();
builder.AddSignIn();
builder.AddModeratoAppModules();
builder.AddModeratoModules();   // last: the audit records the modules registered before it

var app = builder.Build();

if (args is [DemoData.Command, ..])
{
    await DemoData.SeedAsync(app.Services, CancellationToken.None);
    return;
}

app.UseModerato();
#if (aiClients)
app.MapModeratoMcp(HostSettings.McpEndpoint, mcp => mcp.AddModules());
#endif

await app.RunAsync();

public partial class Program;
