using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Files.Abstractions;
using Moderato.Mail.Abstractions;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Mail.Tests;

// The real source through the real keyed, scoped IFiles registration, with scope validation on (ML-19).
public sealed class AttachingCleanFiles
{
    private static readonly Guid FileId = Guid.Parse("00000000-0000-0000-0000-0000000000f1");
    private static readonly MailAttachmentRef Docs = new("docs", "order", "7", FileId);

    [Fact]
    public async Task A_clean_file_is_read_from_the_keyed_files_of_its_module_in_the_tenant_of_the_mail()
    {
        var tenant = Guid.NewGuid();
        var files = new FakeFiles(Delivered(FileState.Clean, new FileContent(new MemoryStream([1, 2, 3]), 3)));
        await using var provider = Provider(files);

        var attachment = await Source(provider).OpenAsync(Docs, tenant, TestContext.Current.CancellationToken);

        Assert.Equal("invoice.pdf", attachment.Name);
        Assert.Equal([1, 2, 3], attachment.Content.ToArray());
        Assert.Equal(new TenantId(tenant), files.TenantSeen);
        Assert.Equal(("order", "7"), files.OwnerSeen);
    }

    [Fact]
    public async Task A_tenant_mail_never_reads_files_in_the_host_scope()
    {
        var files = new FakeFiles(Delivered(FileState.Clean, new FileContent(new MemoryStream([1]), 1)));
        await using var provider = Provider(files, hasTenants: false);

        await Assert.ThrowsAsync<MailSendException>(
            () => Source(provider).OpenAsync(Docs, Guid.NewGuid(), TestContext.Current.CancellationToken));

        Assert.Null(files.OwnerSeen);
    }

    [Theory]
    [InlineData(FileState.Pending)]
    [InlineData(FileState.Scanning)]
    [InlineData(FileState.Infected)]
    [InlineData(FileState.ScanFailed)]
    public async Task A_file_that_is_not_clean_stops_the_mail(FileState state)
    {
        await using var provider = Provider(new FakeFiles(Delivered(state, new FileContent(new MemoryStream([1]), 1))));

        var failure = await Assert.ThrowsAsync<MailSendException>(
            () => Source(provider).OpenAsync(Docs, null, TestContext.Current.CancellationToken));

        Assert.Contains("not clean", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_missing_file_stops_the_mail()
    {
        await using var gone = Provider(new FakeFiles(null));
        await using var empty = Provider(new FakeFiles(Delivered(FileState.Clean, new FileMissing())));

        await Assert.ThrowsAsync<MailSendException>(
            () => Source(gone).OpenAsync(Docs, null, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<MailSendException>(
            () => Source(empty).OpenAsync(Docs, null, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_module_without_files_stops_the_mail()
    {
        await using var provider = Provider(new FakeFiles(null));

        await Assert.ThrowsAsync<MailSendException>(() => Source(provider).OpenAsync(
            Docs with { Module = "other" }, null, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_file_delivered_as_a_redirect_is_downloaded()
    {
        int port;
        using (var probe = new TcpListener(IPAddress.Loopback, 0))
        {
            probe.Start();
            port = ((IPEndPoint)probe.LocalEndpoint).Port;
        }

        using var listener = new HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        var serving = Task.Run(async () =>
        {
            var context = await listener.GetContextAsync();
            await context.Response.OutputStream.WriteAsync(new byte[] { 9, 8 }, TestContext.Current.CancellationToken);
            context.Response.Close();
        }, TestContext.Current.CancellationToken);
        var location = new Uri($"http://127.0.0.1:{port}/file");
        await using var provider = Provider(new FakeFiles(Delivered(
            FileState.Clean,
            new FileRedirect(location, new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero)))));

        var attachment = await Source(provider).OpenAsync(Docs, null, TestContext.Current.CancellationToken);
        await serving;

        Assert.Equal([9, 8], attachment.Content.ToArray());
    }

    private static IMailAttachmentSource Source(ServiceProvider provider) =>
        provider.GetRequiredService<IMailAttachmentSource>();

    private static DeliveredFile Delivered(FileState state, FileDownload download) =>
        new(new StoredFile(FileId, "invoice.pdf", "application/pdf", 3, null, state, "u1"), download);

    private static ServiceProvider Provider(FakeFiles files, bool hasTenants = true)
    {
        var services = new ServiceCollection();
        services.AddModeratoMail(configure: o =>
        {
            o.AppName = "Test App";
            o.AppUrl = new Uri("https://app.test");
            o.System = new SenderProfile("noreply@app.test");
        });
        if (hasTenants)
            services.AddModeratoMultiTenancy();

        services.AddKeyedScoped<IFiles>("docs", (provider, _) =>
        {
            files.Tenant = provider.GetService<TenantContextAccessor>();
            return files;
        });
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    private sealed class FakeFiles(
        DeliveredFile? delivered
    ) : IFiles
    {
        public TenantContextAccessor? Tenant { get; set; }

        public TenantId? TenantSeen { get; private set; }

        public (string, string)? OwnerSeen { get; private set; }

        public Task<DeliveredFile?> DownloadAsync(FileOwner owner, Guid fileId, CancellationToken cancellationToken)
        {
            TenantSeen = Tenant?.TenantId;
            OwnerSeen = (owner.EntityType, owner.EntityId);
            return Task.FromResult(delivered);
        }

        public Task<DeliveredFile?> DownloadVariantAsync(
            FileOwner owner,
            Guid fileId,
            string variant,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<Result<StoredFile, FilePickUpError>> PickUpAsync(
            FileUpload upload,
            Guid fileId,
            FileOwner owner,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public void Remove(FileOwner owner, Guid fileId) => throw new NotSupportedException();

        public void RemoveAll(FileOwner owner) => throw new NotSupportedException();

        public Task<StoredFile?> FindAsync(FileOwner owner, Guid fileId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
