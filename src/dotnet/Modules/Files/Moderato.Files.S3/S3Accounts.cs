using System.Collections.Concurrent;
using Amazon;
using Amazon.Runtime.Credentials;
using Amazon.S3;
using Microsoft.Extensions.Options;

namespace Moderato.Files.S3;

// One client per account: the SDK shares its connections.
internal sealed class S3Accounts(
    IOptionsMonitor<S3Options> options
) : IDisposable
{
    private readonly ConcurrentDictionary<string, AmazonS3Client> _clients = new(StringComparer.Ordinal);

    public AmazonS3Client ClientOf(string? account) =>
        _clients.GetOrAdd(account ?? Options.DefaultName, name => CreateClient(options.Get(name)));

    public void Dispose()
    {
        foreach (var client in _clients.Values)
            client.Dispose();

        _clients.Clear();
    }

    private static AmazonS3Client CreateClient(S3Options account)
    {
        var config = new AmazonS3Config { ForcePathStyle = account.IsPathStyle };
        if (account.ServiceUrl is { } serviceUrl)
        {
            config.ServiceURL = serviceUrl.AbsoluteUri;
            config.AuthenticationRegion = account.Region;
        }
        else
        {
            config.RegionEndpoint = RegionEndpoint.GetBySystemName(account.Region);
        }

        return new AmazonS3Client(
            account.Credentials ?? DefaultAWSCredentialsIdentityResolver.GetCredentials(config),
            config);
    }
}
