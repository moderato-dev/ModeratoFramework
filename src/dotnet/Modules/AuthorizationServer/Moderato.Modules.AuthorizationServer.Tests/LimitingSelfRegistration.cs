using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Moderato.Modules.AuthorizationServer.Tests;

public sealed class LimitingSelfRegistration
{
    [Theory]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2:ffff::9")]
    [InlineData("93.184.215.14", "::ffff:93.184.215.14")]
    public void Addresses_of_one_connection_share_one_quota(string first, string second) =>
        Assert.Equal((true, false), Register(first, second));

    [Theory]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:3::1")]
    [InlineData("93.184.215.14", "93.184.215.15")]
    [InlineData("::ffff:93.184.215.14", "::ffff:93.184.215.15")]
    public void Another_connection_has_a_quota_of_its_own(string first, string second) =>
        Assert.Equal((true, true), Register(first, second));

    private static (bool First, bool Second) Register(string first, string second)
    {
        using var limiter = new SelfRegistrationLimiter(Options.Create(new AuthorizationServerOptions
        {
            SelfRegistration = { PermitLimit = 1 },
        }));
        return (TryRegister(first), TryRegister(second));

        bool TryRegister(string address) => limiter.TryAcquire(
            new DefaultHttpContext { Connection = { RemoteIpAddress = IPAddress.Parse(address) } },
            out _);
    }
}
