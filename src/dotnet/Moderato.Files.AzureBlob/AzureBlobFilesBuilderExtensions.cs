using Azure.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Moderato.Files.AzureBlob;

/// <summary>Chooses the Azure Blob adapter and its scanner.</summary>
public static class AzureBlobFilesBuilderExtensions
{
    /// <summary>Keeps the files in Azure Blob Storage. Options bind from <see cref="AzureBlobOptions.SectionName"/>.
    /// </summary>
    /// <param name="files">The host's files builder.</param>
    /// <param name="configure">Changes the options of the default account after binding.</param>
    public static ModeratoFilesBuilder UseAzureBlob(
        this ModeratoFilesBuilder files,
        Action<AzureBlobOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(files);
        return files.UseAdapter("AzureBlob", services =>
        {
            services.AddOptions();
            services.AddSingleton<IConfigureOptions<AzureBlobOptions>>(
                provider => new NamedAccounts<AzureBlobOptions>(
                    provider.GetRequiredService<IConfiguration>().GetSection(AzureBlobOptions.SectionName),
                    Bind));
            if (configure is not null)
                services.Configure(configure);

            services.AddSingleton<IValidateOptions<AzureBlobOptions>>(new AzureBlobOptionsValidator());
            services.AddSingleton(provider => new AzureBlobAccounts(
                provider.GetRequiredService<IOptionsMonitor<AzureBlobOptions>>(),
                provider.GetRequiredService<IConfiguration>(),
                provider.GetService<TokenCredential>()));
            services.AddSingleton<IBlobStore>(provider => new AzureBlobStore(
                provider.GetRequiredService<AzureBlobAccounts>(),
                provider.GetRequiredService<TimeProvider>()));
        });
    }

    /// <summary>Takes the verdict of Microsoft Defender for Storage, which scans every new blob; the infrastructure
    /// turns on its malware scanning with index tags as output. The app's identity needs the right to read them
    /// (<c>blobs/tags/read</c>).</summary>
    /// <param name="files">The host's files builder.</param>
    public static ModeratoFilesBuilder UseDefenderForStorage(this ModeratoFilesBuilder files)
    {
        ArgumentNullException.ThrowIfNull(files);
        return files.UseScanner(provider => new DefenderFileScanner(
            provider.GetService<AzureBlobAccounts>() ?? throw new InvalidOperationException(
                "UseDefenderForStorage() scans files in Azure Blob Storage: also call UseAzureBlob().")));
    }

    private static void Bind(IConfigurationSection section, AzureBlobOptions options)
    {
        options.ConnectionStringName = section[nameof(options.ConnectionStringName)];
        if (section[nameof(options.ServiceUri)] is { Length: > 0 } serviceUri)
            options.ServiceUri = new Uri(serviceUri, UriKind.RelativeOrAbsolute);
    }
}
