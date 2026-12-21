using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moderato.Localization.Catalog;

namespace Moderato.Localization;

/// <summary>
/// <see cref="IStringLocalizerFactory"/> over the embedded JSON locale files (ICU MessageFormat). All registered
/// assemblies form one global key space, so every localizer it creates sees every key, whatever the resource source.
/// Files are read once, at first use.
/// </summary>
public sealed class JsonStringLocalizerFactory : IStringLocalizerFactory
{
    private readonly JsonStringLocalizer _localizer;

    /// <summary>Initializes a new instance of the <see cref="JsonStringLocalizerFactory"/> class.</summary>
    /// <param name="options">The registered resources, base language and overlay directory.</param>
    /// <param name="logger">Logs missing keys and invalid translations (each once); optional.</param>
    public JsonStringLocalizerFactory(
        IOptions<ModeratoLocalizationOptions> options,
        ILogger<JsonStringLocalizerFactory>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        var log = (ILogger?)logger ?? NullLogger.Instance;
        var catalog = new Lazy<MessageCatalog>(
            () => Load(options.Value, log),
            LazyThreadSafetyMode.ExecutionAndPublication);
        Translator = new Translator(catalog, log);
        _localizer = new JsonStringLocalizer(Translator);
    }

    /// <summary>Gets the shared lookup and formatting.</summary>
    internal Translator Translator { get; }

    /// <inheritdoc/>
    public IStringLocalizer Create(Type resourceSource) => _localizer;

    /// <inheritdoc/>
    public IStringLocalizer Create(string baseName, string location) => _localizer;

    private static MessageCatalog Load(ModeratoLocalizationOptions options, ILogger logger)
    {
        var own = typeof(JsonStringLocalizerFactory).Assembly;
        var sources = LocaleSources.FromAssembly(own, LocaleSourceKind.Framework)
            .Concat(options.FrameworkAssemblies
                .Where(assembly => assembly != own)
                .SelectMany(assembly => LocaleSources.FromAssembly(assembly, LocaleSourceKind.Framework)))
            .Concat(options.Assemblies
                .Where(assembly => assembly != own)
                .SelectMany(assembly => LocaleSources.FromAssembly(assembly, LocaleSourceKind.Module)))
            .Concat(LocaleSources.FromDirectory(options.OverlayDirectory));
        return MessageCatalog.Load(sources, options.BaseLanguage, logger);
    }
}
