using System.Net;
using System.Security.Cryptography.X509Certificates;
using Moderato.AspNetCore.Identity;

namespace Moderato.Modules.AuthorizationServer.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class RotatingCertificates(
    AuthorizationServerDatabase database
) : IClassFixture<AuthorizationServerDatabase>
{
    private readonly InMemoryAppUserStore _users = new();

    [Fact]
    public async Task A_token_of_the_old_certificate_works_until_that_certificate_is_removed()
    {
        using var old = TestCertificates.Create(validUntilYear: 2030);
        using var renewed = TestCertificates.Create(validUntilYear: 2040);
        await using var before = await StartAsync(old);
        var madeWithOld = await before.ConnectAsync("alice");

        await using var during = await StartAsync(old, renewed);
        var whileBothWork = await during.StatusOfCallAsync(madeWithOld);
        var madeWithRenewed = await during.ConnectAsync("alice");
        await using var after = await StartAsync(renewed);

        Assert.Equal(HttpStatusCode.OK, whileBothWork);
        Assert.Equal(HttpStatusCode.OK, await after.StatusOfCallAsync(madeWithRenewed));
        Assert.Equal(HttpStatusCode.Unauthorized, await after.StatusOfCallAsync(madeWithOld));
    }

    [Fact]
    public async Task Instances_without_the_new_certificate_read_tokens_of_one_that_only_reads_with_it()
    {
        using var old = TestCertificates.Create(validUntilYear: 2030);
        using var renewed = TestCertificates.Create(validUntilYear: 2040);
        await using var notRestarted = await StartAsync(old);
        await using var restarted = await ConnectApp.StartAsync(
            database,
            users: _users,
            server: server => server.UseCertificates(
                _ => TestCertificates.Both(old, renewed) with { OnlyReading = [renewed] }));
        await using var later = await StartAsync(old, renewed);

        var madeOnRestarted = await restarted.ConnectAsync("alice");
        var madeWithRenewed = await later.ConnectAsync("alice");

        Assert.Equal(HttpStatusCode.OK, await notRestarted.StatusOfCallAsync(madeOnRestarted));
        Assert.Equal(HttpStatusCode.OK, await restarted.StatusOfCallAsync(madeWithRenewed));
    }

    private Task<ConnectApp> StartAsync(params X509Certificate2[] certificates) => ConnectApp.StartAsync(
        database,
        users: _users,
        server: server => server.UseCertificates(_ => TestCertificates.Both(certificates)));
}
