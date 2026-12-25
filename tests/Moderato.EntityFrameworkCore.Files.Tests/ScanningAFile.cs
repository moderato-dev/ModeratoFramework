using System.Diagnostics.Metrics;
using System.Net;
using System.Text.Json;
using Moderato.EntityFrameworkCore.Files.Tests.Fixtures;
using Moderato.Files;
using Moderato.Files.Abstractions;

namespace Moderato.EntityFrameworkCore.Files.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ScanningAFile(
    FilesDatabase database
) : IClassFixture<FilesDatabase>,
    IAsyncLifetime
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() =>
        await FilesDatabase.ExecuteAsync(
            database.ConnectionString,
            "DELETE FROM events.Files; DELETE FROM files.Files;",
            Token);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task An_upload_is_scanned_by_itself()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString, isScanning: true);
        using var client = app.CreateClient();

        var fileId = await EventsApp.UploadAsync(client);

        var state = FileState.Scanning;
        for (var attempt = 0; attempt < 100 && state is FileState.Scanning; attempt++)
        {
            await Task.Delay(100, Token);
            state = await EventsApp.StateOfAsync(client, fileId);
        }

        Assert.Equal(FileState.Clean, state);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Malware_goes_to_the_quarantine_and_into_the_security_audit(bool isCentral)
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString, isCentral);
        using var client = app.CreateClient();
        using var alerts = new CountedAlerts();
        var fileId = await EventsApp.UploadAsync(client);
        app.Scanner.Answer(new ScanThreat("Eicar", "v7"));

        await app.ScanAsync();

        var progress = await client.GetStringAsync(EventsApp.Url($"floorplan/upload/{fileId}"), Token);
        Assert.Contains("\"state\":\"Infected\"", progress, StringComparison.Ordinal);
        Assert.Empty(app.BlobsIn("uploads"));
        Assert.Equal([$"{TestTenants.Acme}/floorplans/{fileId}"], app.BlobsIn("quarantine"));
        using var used = await client.PostAsync(EventsApp.Url($"?floorplanId={fileId}"), null, Token);
        Assert.Contains("it holds malware", await used.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
        await app.RelayAsync();
        var record = Assert.Single(
            app.Audit,
            record => record.ScopeKey == "audit.files.infected" && record.EntityId == $"{fileId}");
        Assert.Equal("security", record.Category);
        var parameters = JsonSerializer.Serialize(record.ScopeParameters);
        Assert.All(
            ["Eicar", "v7", "stub", "user-1", "events.floorplan", "\"hash\""],
            expected => Assert.Contains(expected, parameters, StringComparison.Ordinal));
        Assert.Equal([(FilesTelemetry.InfectedInstrument, "events.floorplan")], alerts.Seen);
    }

    [Fact]
    public async Task Malware_that_cannot_be_moved_stays_unusable_and_is_moved_later()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var fileId = await EventsApp.UploadAsync(client);
        app.Scanner.Answer(new ScanThreat());
        app.Store.IsReadOnly = true;

        await Assert.ThrowsAsync<IOException>(app.ScanAsync);
        var state = await EventsApp.StateOfAsync(client, fileId);
        app.Store.IsReadOnly = false;
        app.Time.Advance(TimeSpan.FromMinutes(6));
        await app.ScanAsync();

        Assert.Equal(FileState.Infected, state);
        Assert.Single(app.BlobsIn("quarantine"));
        Assert.Empty(app.BlobsIn("uploads"));
        Assert.Equal(1, app.Scanner.Attempts);
    }

    [Fact]
    public async Task A_clean_verdict_on_other_content_than_was_accepted_does_not_count()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var fileId = await EventsApp.UploadAsync(client, "%PDF-evil");
        var zone = app.Store.Blobs.Keys.Single();
        var accepted = app.Store.Blobs[zone];

        app.Store.Blobs[zone] = "%PDF-good"u8.ToArray();
        await app.ScanAsync();
        app.Store.Blobs[zone] = accepted;
        app.Time.Advance(TimeSpan.FromMinutes(1));
        await app.ScanAsync();

        Assert.Equal(FileState.ScanFailed, await EventsApp.StateOfAsync(client, fileId));
        using var used = await client.PostAsync(EventsApp.Url($"?floorplanId={fileId}"), null, Token);
        Assert.Equal(HttpStatusCode.Conflict, used.StatusCode);
        await app.RelayAsync();
        Assert.Empty(app.BlobsIn("documents"));
    }

    [Fact]
    public async Task A_scanner_that_is_down_is_asked_again()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var fileId = await EventsApp.UploadAsync(client);
        app.Scanner.Scan = (_, _) => throw new HttpRequestException("Connection refused.");

        await app.ScanAsync();
        await app.ScanAsync();   // not due yet
        var state = await EventsApp.StateOfAsync(client, fileId);
        app.Scanner.Answer(new ScanClean());
        app.Time.Advance(TimeSpan.FromSeconds(2));
        await app.ScanAsync();

        Assert.Equal(FileState.Scanning, state);
        Assert.Equal(2, app.Scanner.Attempts);
        Assert.Equal(FileState.Clean, await EventsApp.StateOfAsync(client, fileId));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Without_a_verdict_before_the_deadline_the_scan_failed(bool isWaiting)
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        using var alerts = new CountedAlerts();
        var fileId = await EventsApp.UploadAsync(client);
        app.Scanner.Answer(isWaiting ? new ScanWaiting() : new ScanFailure("Not scanned"));

        await app.ScanAsync();
        app.Time.Advance(TimeSpan.FromMinutes(14));
        await app.ScanAsync();
        var before = await EventsApp.StateOfAsync(client, fileId);
        app.Time.Advance(TimeSpan.FromMinutes(1));
        app.Scanner.Answer(new ScanClean());   // too late
        await app.ScanAsync();

        Assert.Equal(FileState.Scanning, before);
        Assert.Equal(FileState.ScanFailed, await EventsApp.StateOfAsync(client, fileId));
        Assert.Equal([(FilesTelemetry.ScanFailedInstrument, "events.floorplan")], alerts.Seen);
        await app.RelayAsync();
        Assert.Contains(
            app.Audit,
            record => record.ScopeKey == "audit.files.scan-failed" && record.Category == "security");
    }

    [Fact]
    public async Task An_attempt_that_hangs_ends_after_a_third_of_the_deadline()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var fileId = await EventsApp.UploadAsync(client);
        var asked = new TaskCompletionSource();
        app.Scanner.Scan = (_, _) =>
        {
            asked.SetResult();
            return new TaskCompletionSource<FileScanResult>().Task;
        };

        var scan = app.ScanAsync();
        await asked.Task.WaitAsync(Token);
        app.Time.Advance(TimeSpan.FromMinutes(5));
        await scan.WaitAsync(TimeSpan.FromSeconds(30), Token);

        Assert.Equal(FileState.Scanning, await EventsApp.StateOfAsync(client, fileId));
    }

    [Fact]
    public async Task Two_hosts_never_scan_the_same_file_at_once()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        await using var other = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        await EventsApp.UploadAsync(client);
        app.Scanner.Scan = async (_, _) =>
        {
            await other.ScanAsync();
            return new ScanClean();
        };

        await app.ScanAsync();

        Assert.Equal((1, 0), (app.Scanner.Attempts, other.Scanner.Attempts));
    }

    private sealed class CountedAlerts : IDisposable
    {
        private readonly MeterListener _listener = new();

        public CountedAlerts()
        {
            _listener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == FilesTelemetry.MeterName)
                    listener.EnableMeasurementEvents(instrument);
            };
            _listener.SetMeasurementEventCallback<long>((instrument, _, tags, _) =>
                Seen.Add((instrument.Name, $"{tags.ToArray().Single(t => t.Key == FilesTelemetry.PurposeTag).Value}")));
            _listener.Start();
        }

        public List<(string Instrument, string Purpose)> Seen { get; } = [];

        public void Dispose() => _listener.Dispose();
    }
}
