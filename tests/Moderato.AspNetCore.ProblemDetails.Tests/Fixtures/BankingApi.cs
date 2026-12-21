using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moderato.Localization;

namespace Moderato.AspNetCore.ProblemDetails.Tests.Fixtures;

/// <summary>
/// A tiny Banking host on the test server: the host wiring the package doc shows, plus extra endpoints per test.
/// </summary>
public static class BankingApi
{
    public const string ErrorDocs = "https://docs.example.com/errors/";

    public static async Task<WebApplication> StartAsync(
        Action<WebApplication>? map = null,
        string environment = "Production",
        Action<IServiceCollection>? services = null,
        Action<IApplicationBuilder>? pipeline = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();

        builder.Services.AddModeratoProblemDetails(options => options.ErrorTypeBaseUri = new Uri(ErrorDocs));
        builder.Services.AddModeratoLocalization(
            options => options.AddResources(TestsMessages.Assembly, TestsMessages.GetParameters));
        builder.Services.AddSingleton<OpenAccountHandler>();
        services?.Invoke(builder.Services);

        var app = builder.Build();
        app.UseRequestLocalization(options => options
            .SetDefaultCulture("en")
            .AddSupportedCultures("en", "nl")
            .AddSupportedUICultures("en", "nl"));
        app.UseModeratoProblemDetails();
        pipeline?.Invoke(app);
        OpenAccountEndpoint.Map(app.MapGroup("/banking"));
        map?.Invoke(app);

        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    public static CultureInfo Dutch { get; } = CultureInfo.GetCultureInfo("nl");
}
