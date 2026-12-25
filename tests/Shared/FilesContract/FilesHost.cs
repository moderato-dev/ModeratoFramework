using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Moderato.Files.Contract;

internal static class FilesHost
{
    public static IHost With(
        Action<ModeratoFilesBuilder> configure,
        params (string Key, string? Value)[] settings)
    {
        var builder = Host.CreateEmptyApplicationBuilder(settings: null);
        builder.Configuration.AddInMemoryCollection(
            settings.Select(setting => KeyValuePair.Create(setting.Key, setting.Value)));
        builder.AddModeratoFiles(configure);
        return builder.Build();
    }

    public static IBlobStore Store(this IHost host) => host.Services.GetRequiredService<IBlobStore>();
}
