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

    private Task<ConnectApp> StartAsync(params X509Certificate2[] certificates) => ConnectApp.StartAsync(
        database,
        users: _users,
        server: server => server.UseCertificates(_ => TestCertificates.Both(certificates)));
}
