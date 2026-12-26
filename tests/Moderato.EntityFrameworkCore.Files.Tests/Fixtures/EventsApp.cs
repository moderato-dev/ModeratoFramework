using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Files;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.Primitives;
using Moderato.Files;
using Moderato.Files.Abstractions;
using Moderato.Files.Tests.Fixtures;
using Moderato.Localization;
using Moderato.Messaging;
using Moderato.Messaging.InProcess;
using Moderato.Modularity;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;

namespace Moderato.EntityFrameworkCore.Files.Tests.Fixtures;

/// <summary>An app with one module that has files; its records lie in the module itself or in a central
/// module.</summary>
internal sealed class EventsApp : IAsyncDisposable
{
    public static readonly JsonSerializerOptions Json = JsonSerializerOptions.Web;

    private readonly WebApplication _app;
    private readonly string _connectionString;
    private readonly string _host;

    private EventsApp(WebApplication app, string connectionString, bool isCentral, InMemoryBlobStore store)
    {
        _app = app;
        _connectionString = connectionString;
        _host = isCentral ? FilesModule.ModuleName : EventsModule.ModuleName;
        Store = store;
    }

    public InMemoryBlobStore Store { get; }

    public StubScanner Scanner => (StubScanner)_app.Services.GetRequiredService<IFileScanner>();

    public FakeTimeProvider Time => (FakeTimeProvider)Store.Time;

    public IReadOnlyCollection<AuditRecordedIntegrationEvent> Audit =>
        _app.Services.GetRequiredService<AuditTrail>().Records;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static async Task<EventsApp> StartAsync(
        string connectionString,
        bool isCentral = false,
        bool hasLinks = true,
        bool isScanning = false,
        params (string Key, string Value)[] settings)
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero));
        var store = new InMemoryBlobStore { Time = time, CanCreateLinks = hasLinks };
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:app"] = connectionString,
            ["Test:Central"] = $"{isCentral}",
            ["Moderato:Files:ContainerCreation"] = "Create",
            ["Moderato:Files:Containers:uploads:Delivery"] = "Stream",
            ["Moderato:Files:Containers:documents:Delivery"] = "Stream",
            ["Moderato:Files:Containers:quarantine:Delivery"] = "Stream",
            ["Moderato:Files:Uploads:MaxSize"] = "1000000",
            ["Moderato:Files:Uploads:AllowedExtensions:0"] = "pdf",
            ["Moderato:Files:Uploads:AllowedExtensions:1"] = "mp4",
            ["Moderato:Files:Uploads:AllowedExtensions:2"] = "webp",
        });
        builder.Configuration.AddInMemoryCollection(
            settings.Select(setting => KeyValuePair.Create(setting.Key, (string?)setting.Value)));
        builder.Services.AddSingleton<TimeProvider>(time);
        builder.Services.AddSingleton<AuditTrail>();
        builder.Services.AddSingleton<BrokenSaves>();
        builder.Services.AddModeratoLocalization(_ => { });
        builder.Services.AddModeratoProblemDetails();
        builder.Services.AddModeratoTestAuthentication();
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton<ITenantCatalog>(new TenantCatalog());
        builder.Services.AddModeratoCurrentUser();
        builder.Services.AddModeratoTenantResolution(tenants => tenants.UseClaim());
        builder.Services.AddModeratoEndpoints();
        builder.AddModeratoFiles(files => files
            .UseAdapter("InMemory", services => services.AddSingleton<IBlobStore>(store))
            .UseScanner(_ => new StubScanner()));
        builder.AddModule<EventsModule>();
        if (isCentral)
            builder.AddModule<FilesModule>();
        builder.AddModeratoMessaging(m => m.UseInProcess().ConfigureRelay(options => options.IsEnabled = false));

        // The other tests scan when they say so (ScanAsync).
        if (!isScanning)
            builder.Services.Remove(builder.Services.Single(d => d.ImplementationType == typeof(FileScanService)));

        var app = builder.Build();
        app.UseModeratoProblemDetails();
        app.UseAuthentication();
        app.UseModeratoCurrentUser();
        app.UseModeratoTenantResolution();
        app.UseAuthorization();
        app.MapModules();
        await app.StartAsync(Token);
        return new EventsApp(app, connectionString, isCentral, store);
    }

    public RouteEndpoint EndpointOf(string method, string pattern) =>
        _app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().Single(endpoint =>
            endpoint.RoutePattern.RawText!.EndsWith($"/{pattern}", StringComparison.Ordinal)
            && endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Contains(method));

    public HttpClient CreateClient(string tenantId = TestTenants.Acme, string userId = "user-1")
    {
        var client = _app.GetTestClient();
        client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.UserId, userId);
        client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.TenantId, tenantId);
        return client;
    }

    public static async Task<StartedFileUploadResponse> StartUploadAsync(
        HttpClient client,
        string fileName,
        long size,
        string action = "floorplan")
    {
        using var response = await client.PostAsJsonAsync(
            Url($"{action}/upload"),
            new StartFileUploadRequest(fileName, size),
            Token);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<StartedFileUploadResponse>(Json, Token))!;
    }

    public static async Task<Guid> UploadAsync(HttpClient client, string text = "%PDF-plan")
    {
        var started = await StartUploadAsync(client, "plan.pdf", text.Length);
        using var response = await SendContentAsync(client, started.FileId, text);
        response.EnsureSuccessStatusCode();
        return started.FileId;
    }

    public static async Task<HttpResponseMessage> SendContentAsync(HttpClient client, Guid fileId, string text)
    {
        // A browser sends no type for a file it does not know.
        using var content = new ByteArrayContent(Encoding.UTF8.GetBytes(text));
        return await client.PutAsync(Url($"floorplan/upload/{fileId}/content"), content, Token);
    }

    public async Task<long> CreateEventWithFileAsync(HttpClient client, string text = "%PDF-plan")
    {
        var fileId = await UploadAsync(client, text);
        await ScanAsync();
        using var response = await client.PostAsync(Url($"?floorplanId={fileId}"), null, Token);
        response.EnsureSuccessStatusCode();
        await RelayAsync();
        return await response.Content.ReadFromJsonAsync<long>(Token);
    }

    // Uploads a photo, scans it and picks it up for a new event; the variants are made when the relay has run.
    public async Task<(long EventId, Guid FileId)> CreateEventWithPhotoAsync(HttpClient client, byte[] webp)
    {
        var started = await StartUploadAsync(client, "photo.webp", webp.Length, "photo");
        using var content = new ByteArrayContent(webp);
        using var sent = await client.PutAsync(Url($"photo/upload/{started.FileId}/content"), content, Token);
        sent.EnsureSuccessStatusCode();
        await ScanAsync();
        using var response = await client.PostAsync(Url($"photo?photoId={started.FileId}"), null, Token);
        response.EnsureSuccessStatusCode();
        await RelayAsync();
        return (await response.Content.ReadFromJsonAsync<long>(Token), started.FileId);
    }

    // One pass over the files that are due now.
    public async Task ScanAsync()
    {
        var scans = _app.Services.GetRequiredService<FileScans>();
        foreach (var scan in await scans.ClaimAsync(_host, 100, Token))
            await scans.ScanAsync(scan, Token);
    }

    public static async Task<FileState> StateOfAsync(HttpClient client, Guid fileId) =>
        (await client.GetFromJsonAsync<FileUploadResponse>(Url($"floorplan/upload/{fileId}"), Json, Token))!.State;

    public Task ExecuteAsync(string statement) => FilesDatabase.ExecuteAsync(_connectionString, statement, Token);

    // A few rounds: a handled message leaves audit records in the outbox.
    public async Task RelayAsync()
    {
        for (var round = 0; round < 4; round++)
            await _app.Services.GetRequiredService<OutboxRelay>().RelayOnceAsync(Token);
    }

    public void BreakSaves(bool isOn) => _app.Services.GetRequiredService<BrokenSaves>().IsOn = isOn;

    public async Task<FileCleanupResult> CleanUpAsync()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredKeyedService<IFileCleanup>(_host).CleanUpAsync(Token);
    }

    public Task<int> CountRecordsAsync() => InTenantAsync(TestTenants.Acme, services =>
        ((DbContext)(_host == FilesModule.ModuleName
            ? services.GetRequiredService<FilesDbContext>()
            : services.GetRequiredService<EventsDbContext>())).Set<FileRow>().CountAsync(Token));

    public async Task<T> InTenantAsync<T>(string tenantId, Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(tenantId, null));
        return await action(scope.ServiceProvider);
    }

    public IEnumerable<string> BlobsIn(string container) =>
        Store.Blobs.Keys.Where(blob => blob.Container.Name == container).Select(blob => blob.Key);

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    public static Uri Url(string path) => new($"/api/events/{path}", UriKind.Relative);

    private sealed class TenantCatalog : ITenantCatalog
    {
        private static readonly TenantInfo[] Tenants =
        [
            new(TenantId.Parse(TestTenants.Acme, null), TenantSlug.From("acme"), "Acme"),
            new(TenantId.Parse(TestTenants.Globex, null), TenantSlug.From("globex"), "Globex"),
        ];

        public Task<IReadOnlyList<TenantInfo>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<TenantInfo>>(Tenants);

        public Task<TenantInfo?> FindAsync(TenantId tenantId, CancellationToken cancellationToken) =>
            Task.FromResult(Tenants.FirstOrDefault(tenant => tenant.Id == tenantId));
    }
}
