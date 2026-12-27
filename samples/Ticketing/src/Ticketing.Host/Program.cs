using Moderato.Hosting;
using Ticketing.Host.Seeding;
using Ticketing.Host.Setup;

var builder = WebApplication.CreateBuilder(args);

builder.AddPlatform();
builder.AddSignIn();
builder.AddTicketingModules();
builder.AddModeratoModules();   // last: the audit records the modules registered before it

var app = builder.Build();

if (args is [DemoData.Command, ..])
{
    await DemoData.SeedAsync(app.Services, CancellationToken.None);
    return;
}

app.UseModerato();
app.MapTicketing();

await app.RunAsync();

public partial class Program;
