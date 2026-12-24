using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Files.Abstractions;
using Moderato.Files.Tests.Fixtures;
using Moderato.Files;
using Moderato.Messaging;
using Moderato.EntityFrameworkCore.Files.Tests.Fixtures;

namespace Moderato.EntityFrameworkCore.Files.Tests;

public sealed class RegisteringFiles
{
    [Fact]
    public void The_host_must_choose_its_limits_and_configure_every_container()
    {
        var message = StartupErrorOf([], m => m
            .UseEntityFrameworkFiles<EventsDbContext>(files => files.Upload(EventFiles.Floorplan))
            .HostEntityFrameworkFiles<EventsDbContext>());

        Assert.Contains("Moderato:Files:Uploads:MaxSize is not set", message, StringComparison.Ordinal);
        Assert.Contains("Moderato:Files:Uploads:AllowedExtensions", message, StringComparison.Ordinal);
        Assert.Contains("Container 'uploads' is not configured", message, StringComparison.Ordinal);
        Assert.Contains("Container 'documents' is not configured", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_module_without_a_host_for_its_records_does_not_start()
    {
        var message = StartupErrorOf([], m => m.UseEntityFrameworkFiles<EventsDbContext>(
            files => files.StoredIn("files").Upload(EventFiles.Floorplan)));

        Assert.Contains("keeps its files in module 'files'", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_folder_belongs_to_one_module()
    {
        var message = StartupErrorOf(
            ["products"],
            m => m.UseEntityFrameworkFiles<EventsDbContext>(files => files.Upload(EventFiles.Floorplan)));

        Assert.Contains(
            "Folder 'floorplans' is used by modules events and products",
            message,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("products.floorplan", "documents", "is not 'events.")]
    [InlineData("events.Floorplan", "documents", "is not 'events.")]
    [InlineData("events.floorplan", "uploads", "temporary zone")]
    public void A_wrong_definition_is_refused_when_the_module_registers(
        string purpose,
        string container,
        string expected)
    {
        var upload = new FileUpload(purpose)
        {
            Container = container,
            Folder = "floorplans",
            MaxSize = 1.Megabytes,
            Types = [FileType.Pdf],
        };

        var exception = Assert.Throws<ArgumentException>(
            () => new ServiceCollection().AddMessaging(
                "events",
                m => m.UseEntityFrameworkFiles<EventsDbContext>(files => files.Upload(upload))));

        Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
    }

    private static string StartupErrorOf(string[] otherModules, Action<ModuleMessagingBuilder> configure)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddMessaging("events", configure);
        foreach (var module in otherModules)
        {
            services.AddMessaging(module, m => m.UseEntityFrameworkFiles<FilesDbContext>(
                files => files.Upload(EventFiles.Floorplan with { Purpose = $"{module}.floorplan" })));
        }

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<FileUploadOptions>>();
        return Assert.Throws<OptionsValidationException>(() => options.Value).Message;
    }
}
