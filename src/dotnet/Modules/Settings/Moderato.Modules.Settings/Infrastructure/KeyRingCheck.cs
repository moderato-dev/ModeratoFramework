using Moderato.Modules.Settings.Infrastructure.Database;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.OpenApi;
using Moderato.Settings;

namespace Moderato.Modules.Settings.Infrastructure;

// Who can read the key ring can read the secrets: it may not lie next to them, nor be readable where it lies.
internal sealed class KeyRingCheck(
    ISecretStore store,
    IOptions<KeyManagementOptions> keyRing
) : IHostedLifecycleService
{
    private static readonly XName RequiresEncryption =
        XName.Get("requiresEncryption", "http://schemas.asp.net/2015/03/dataProtection");

    public Task StartingAsync(CancellationToken cancellationToken)
    {
        // A test replaces the store with a fake; the build has no key ring.
        if (store is DatabaseSecretStore && !BuildTimeDocument.IsGenerating && ProblemOf(keyRing.Value) is { } problem)
        {
            throw new InvalidOperationException(
                $"UseDatabaseSecretStore() needs a protected key ring: {problem} Use builder.Services"
                + ".AddDataProtection().SetApplicationName(...).PersistKeysToFileSystem(...) or another place outside "
                + "the database, with .ProtectKeysWithCertificate(...) or .ProtectKeysWithDpapi().");
        }

        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static string? ProblemOf(KeyManagementOptions options)
    {
        if (options.XmlRepository is not { } repository)
            return "the host does not say where its keys are stored.";

        // By name: the package of this repository is not a dependency.
        if (repository.GetType().Namespace == "Microsoft.AspNetCore.DataProtection.EntityFrameworkCore")
            return "its keys are stored in a database.";

        if (options.XmlEncryptor is null or NullXmlEncryptor)
            return "its keys are stored unencrypted.";

        // Protection counts for new keys only; an older one stays readable and may still be the one in use.
        return repository.GetAllElements().Any(IsReadable)
            ? "it still has a key from before it was protected. Remove that key; who is signed in signs in again."
            : null;
    }

    private static bool IsReadable(XElement key) => key.DescendantsAndSelf().Any(
        element => element.Name.LocalName == "unencryptedKey" || (bool?)element.Attribute(RequiresEncryption) == true);
}
