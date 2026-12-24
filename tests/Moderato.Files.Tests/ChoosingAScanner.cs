using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Moderato.Files.Tests.Fixtures;

namespace Moderato.Files.Tests;

public sealed class ChoosingAScanner
{
    private static readonly BlobLocation Blob = new(new BlobContainer(null, "uploads"), "floorplans/1");

    private readonly InMemoryBlobStore _store = new();

    private static string Eicar => @"X5O!P%@AP[4\PZX54(P^)7CC)7}$EICAR-STANDARD-" + Rest;

    private static string Rest => "ANTIVIRUS-TEST-FILE!$H+H*";

    private FakeTimeProvider Time => (FakeTimeProvider)_store.Time;

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    public async Task The_dev_scanner_finds_the_test_text_anywhere(string environment)
    {
        using var host = HostIn(environment, files => files.UseDevScanner());
        var scanner = host.Services.GetRequiredService<IFileScanner>();

        Assert.True(await ScanAsync(scanner, "%PDF-1.7 " + Eicar) is ScanThreat);
        Assert.True(await ScanAsync(scanner, new string(' ', 81900) + Eicar) is ScanThreat);
        Assert.True(await ScanAsync(scanner, "%PDF-1.7") is ScanClean);
    }

    [Fact]
    public async Task The_dev_scanner_can_take_a_while()
    {
        using var host = HostIn("Development", files => files.UseDevScanner(TimeSpan.FromSeconds(5)));
        var scanner = host.Services.GetRequiredService<IFileScanner>();
        var receivedAt = Time.GetUtcNow();

        Assert.True(await ScanAsync(scanner, "%PDF", receivedAt) is ScanWaiting);
        Time.Advance(TimeSpan.FromSeconds(5));
        Assert.True(await ScanAsync(scanner, "%PDF", receivedAt) is ScanClean);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void The_dev_scanner_does_not_start_elsewhere(string environment)
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => HostIn(environment, files => files.UseDevScanner()));

        Assert.Contains($"not for '{environment}'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scanning_nothing_is_an_explicit_choice()
    {
        using var host = HostIn("Production", files => files.UseNoScanner());

        Assert.True(await ScanAsync(host.Services.GetRequiredService<IFileScanner>(), Eicar) is ScanClean);
    }

    [Fact]
    public void A_host_has_one_scanner() =>
        Assert.Throws<InvalidOperationException>(
            () => HostIn("Development", files => files.UseNoScanner().UseDevScanner()));

    private async Task<FileScanResult> ScanAsync(
        IFileScanner scanner,
        string content,
        DateTimeOffset receivedAt = default)
    {
        _store.Blobs[Blob] = Encoding.ASCII.GetBytes(content);
        return await scanner.ScanAsync(
            new ScannedFile(_store, Blob, content.Length, receivedAt),
            TestContext.Current.CancellationToken);
    }

    private IHost HostIn(string environment, Action<ModeratoFilesBuilder> configure)
    {
        var builder = Host.CreateEmptyApplicationBuilder(
            new HostApplicationBuilderSettings { EnvironmentName = environment });
        builder.Services.AddSingleton<TimeProvider>(Time);
        builder.AddModeratoFiles(files =>
        {
            files.UseAdapter("InMemory", services => services.AddSingleton<IBlobStore>(_store));
            configure(files);
        });
        return builder.Build();
    }
}
