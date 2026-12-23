using System.Reflection;
using Moderato.Results;

namespace Moderato.Localization;

/// <summary>Which locale files to load. Each module registers its own assembly explicitly (no assembly scanning), with
/// the generated parameter reader of its domain errors: <c>services.AddModeratoLocalization(o =&gt;
/// o.AddResources(BankingMessages.Assembly, BankingMessages.GetParameters))</c>.</summary>
public sealed class ModeratoLocalizationOptions
{
    private readonly List<Assembly> _assemblies = [];
    private readonly List<Assembly> _frameworkAssemblies = [];
    private readonly List<Func<DomainError, IReadOnlyDictionary<string, object?>?>> _errorParameters = [];

    /// <summary>
    /// Gets or sets the base language: the last fallback for every culture (default <c>en</c>).
    /// Must match <c>ModeratoBaseLanguage</c> of the projects whose locale files are checked at build time.
    /// </summary>
    public string BaseLanguage { get; set; } = "en";

    /// <summary>
    /// Gets or sets an optional directory with <c>&lt;language&gt;.json</c> files (e.g. <c>nl.json</c>,
    /// <c>nl-BE.json</c>) that override or add keys at runtime, read once at first use. A missing directory is ignored.
    /// </summary>
    public string? OverlayDirectory { get; set; }

    internal IReadOnlyList<Assembly> Assemblies => _assemblies;

    internal IReadOnlyList<Assembly> FrameworkAssemblies => _frameworkAssemblies;

    internal IReadOnlyList<Func<DomainError, IReadOnlyDictionary<string, object?>?>> ErrorParameters =>
        _errorParameters;

    /// <summary>Loads the locale files embedded in <paramref name="assembly"/> (<c>locales/&lt;language&gt;.json</c>).
    /// <paramref name="errorParameters"/> reads the translation parameters of its domain errors: the generated
    /// <c>&lt;Module&gt;Messages.GetParameters</c>, <see langword="null"/> for an error it does not know.</summary>
    public ModeratoLocalizationOptions AddResources(
        Assembly assembly,
        Func<DomainError, IReadOnlyDictionary<string, object?>?>? errorParameters = null)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        if (!_assemblies.Contains(assembly))
        {
            _assemblies.Add(assembly);
        }

        AddErrorParameters(errorParameters);
        return this;
    }

    /// <summary>For Moderato packages: loads the locale files embedded in <paramref name="assembly"/> as framework
    /// texts. A module that defines the same key fails at first use; an application rewords a framework text in the
    /// overlay (<see cref="OverlayDirectory"/>).</summary>
    /// <param name="assembly">The package assembly with the embedded locale files.</param>
    /// <param name="errorParameters">Optional: reads the translation parameters of the package's errors.</param>
    public ModeratoLocalizationOptions AddFrameworkResources(
        Assembly assembly,
        Func<DomainError, IReadOnlyDictionary<string, object?>?>? errorParameters = null)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        if (!_frameworkAssemblies.Contains(assembly))
        {
            _frameworkAssemblies.Add(assembly);
        }

        AddErrorParameters(errorParameters);
        return this;
    }

    private void AddErrorParameters(Func<DomainError, IReadOnlyDictionary<string, object?>?>? errorParameters)
    {
        if (errorParameters is not null && !_errorParameters.Contains(errorParameters))
        {
            _errorParameters.Add(errorParameters);
        }
    }
}
