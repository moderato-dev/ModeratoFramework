using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Moderato.Files.FileSystem;

/// <summary>Chooses the file system adapter.</summary>
public static class FileSystemFilesBuilderExtensions
{
    /// <summary>Keeps the files in directories. No download links, so every container streams; several hosts need the
    /// same shared directory. Options bind from <see cref="FileSystemOptions.SectionName"/>.</summary>
    /// <param name="files">The host's files builder.</param>
    /// <param name="configure">Changes the options of the default account after binding.</param>
    public static ModeratoFilesBuilder UseFileSystem(
        this ModeratoFilesBuilder files,
        Action<FileSystemOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(files);
        return files.UseAdapter("FileSystem", services =>
        {
            services.AddOptions();
            services.AddSingleton<IConfigureOptions<FileSystemOptions>>(
                provider => new NamedAccounts<FileSystemOptions>(
                    provider.GetRequiredService<IConfiguration>().GetSection(FileSystemOptions.SectionName),
                    (section, options) => options.RootPath = section[nameof(options.RootPath)]));
            if (configure is not null)
                services.Configure(configure);

            services.AddSingleton<IValidateOptions<FileSystemOptions>>(new FileSystemOptionsValidator());
            services.AddSingleton<IBlobStore>(provider => new FileSystemBlobStore(
                provider.GetRequiredService<IOptionsMonitor<FileSystemOptions>>(),
                provider.GetRequiredService<IHostEnvironment>().ContentRootPath));
        });
    }
}
