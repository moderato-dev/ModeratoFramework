using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modularity;

namespace Moderato.AspNetCore.Mcp.Tests;

internal static class OrdersApp
{
    private static readonly string[] All =
        [OrdersModule.Read, OrdersModule.Change, OrdersModule.Delete, Permissions.AccountsRead];

    public static Task<TestApp> StartAsync() => TestApp.StartAsync(
        app => app.MapModeratoMcp("/mcp", mcp => mcp.AddModule<OrdersModule>()),
        builder =>
        {
            builder.AddModule<OrdersModule>();
            // As the permission groups of the authorization server do.
            builder.Services.Configure<PermissionOptions>(options =>
            {
                options.SetEffect(PermissionEffect.Reads, OrdersModule.Read);
                options.SetEffect(PermissionEffect.Changes, OrdersModule.Read, OrdersModule.Change);
                options.SetEffect(PermissionEffect.Destroys, OrdersModule.Delete);
            });
        });

    public static async Task WithClientAsync(Func<McpClient, Task> use)
    {
        await using var app = await StartAsync();
        await using var client = await app.ConnectAsync(All);
        await use(client);
    }

    public static Dictionary<string, object?> Arguments(object arguments) =>
        JsonSerializer.SerializeToElement(arguments, JsonSerializerOptions.Web).EnumerateObject()
            .ToDictionary(argument => argument.Name, argument => (object?)argument.Value);
}
