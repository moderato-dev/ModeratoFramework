using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.OpenApi.Tests;

/// <summary>
/// <c>dotnet build</c> writes the document by starting the host with a mock server (GetDocument.Insider): settings that
/// only a deployed host has (secrets, partner addresses) are missing there, so start-up validation must not stop it.
/// </summary>
public sealed class GeneratingTheDocumentAtBuildTime
{
    [Fact]
    public async Task Start_up_validation_of_options_is_skipped_while_the_document_is_generated()
    {
        await using var app = Host(isGeneratingDocument: true);

        await app.StartAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(
            await OpenApiDocuments.GetAsync(app.Services, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Start_up_validation_of_options_still_stops_a_host_that_runs()
    {
        await using var app = Host(isGeneratingDocument: false);

        await Assert.ThrowsAsync<OptionsValidationException>(
            () => app.StartAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public void A_test_run_is_not_a_build_time_document_run()
    {
        Assert.False(BuildTimeDocument.IsGenerating);
    }

    private static WebApplication Host(bool isGeneratingDocument)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddOptions<PartnerOptions>().ValidateDataAnnotations().ValidateOnStart();
        builder.Services.AddOpenApi("v1");
        builder.Services.AddModeratoOpenApi("v1", configure: null, isGeneratingDocument);
        var app = builder.Build();
        app.MapModeratoOpenApi();
        return app;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "CA1812",
        Justification = "Created by the options system.")]
    private sealed class PartnerOptions
    {
        [Required]
        public string? WebhookSecret { get; set; }
    }
}
