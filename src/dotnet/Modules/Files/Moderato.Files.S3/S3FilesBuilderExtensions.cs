using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Moderato.Files.S3;

/// <summary>Chooses the S3 adapter.</summary>
public static class S3FilesBuilderExtensions
{
    /// <summary>Keeps the files in Amazon S3 or a storage that speaks its API. Options bind from
    /// <see cref="S3Options.SectionName"/>.</summary>
    /// <param name="files">The host's files builder.</param>
    /// <param name="configure">Changes the options of the default account after binding.</param>
    public static ModeratoFilesBuilder UseS3(
        this ModeratoFilesBuilder files,
        Action<S3Options>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(files);
        return files.UseAdapter("S3", services =>
        {
            services.AddOptions();
            services.AddSingleton<IConfigureOptions<S3Options>>(
                provider => new NamedAccounts<S3Options>(
                    provider.GetRequiredService<IConfiguration>().GetSection(S3Options.SectionName),
                    Bind));
            if (configure is not null)
                services.Configure(configure);

            services.AddSingleton<IValidateOptions<S3Options>>(new S3OptionsValidator());
            services.AddSingleton(provider => new S3Accounts(
                provider.GetRequiredService<IOptionsMonitor<S3Options>>()));
            services.AddSingleton<IBlobStore>(provider => new S3BlobStore(
                provider.GetRequiredService<S3Accounts>()));
        });
    }

    private static void Bind(IConfigurationSection section, S3Options options)
    {
        options.Region = section[nameof(options.Region)];
        if (section[nameof(options.ServiceUrl)] is { Length: > 0 } serviceUrl)
            options.ServiceUrl = new Uri(serviceUrl, UriKind.RelativeOrAbsolute);

        if (section[nameof(options.IsPathStyle)] is { Length: > 0 } isPathStyle)
            options.IsPathStyle = bool.Parse(isPathStyle);
    }
}
