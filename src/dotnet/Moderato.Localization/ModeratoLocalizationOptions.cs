using System.Reflection;
using Moderato.Results;

namespace Moderato.Localization;

/// <summary>
/// Which locale files to load. Each module registers its own assembly explicitly (no assembly scanning), with the
/// generated parameter reader of its domain errors:
/// <c>services.AddModeratoLocalization(o =&gt; o.AddResources(BankingMessages.Assembly,
/// BankingMessages.GetParameters))</c>.
/// </summary>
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

    /// <summary>
    /// Gets the assemblies whose embedded <c>locales/&lt;language&gt;.json</c> files are loaded, in registration order.
    /// </summary>
    internal IReadOnlyList<Assembly> Assemblies => _assemblies;

    /// <summary>
    /// Gets the Moderato package assemblies whose locale files are framework texts, in registration order.
    /// </summary>
    internal IReadOnlyList<Assembly> FrameworkAssemblies => _frameworkAssemblies;

    /// <summary>Gets the generated parameter readers, in registration order.</summary>
    internal IReadOnlyList<Func<DomainError, IReadOnlyDictionary<string, object?>?>> ErrorParameters =>
        _errorParameters;

    /// <summary>
    /// Loads the locale files embedded in <paramref name="assembly"/> (<c>locales/&lt;language&gt;.json</c>).
    /// Registering the same assembly or reader twice has no extra effect.
    /// </summary>
    /// <param name="assembly">The assembly with the embedded locale files; the generated
    /// <c>&lt;Module&gt;Messages.Assembly</c>.</param>
    /// <param name="errorParameters">
    /// Optional: reads the translation parameters of the assembly's domain errors without reflection; the generated
    /// <c>&lt;Module&gt;Messages.GetParameters</c>. Returns <see langword="null"/> for errors it does not know.
    /// </param>
    /// <returns>These options, for chaining.</returns>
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

    /// <summary>
    /// For Moderato packages (ETags, Idempotency, MultiTenancy): loads the locale files embedded in
    /// <paramref name="assembly"/> as framework texts, like those of <c>Moderato.Localization</c> itself. Keys are
    /// global: a module or another package that defines the same key fails at first use; an application rewords a
    /// framework text in the overlay (<see cref="OverlayDirectory"/>). Registering the same assembly or reader twice
    /// has no extra effect.
    /// </summary>
    /// <param name="assembly">The package assembly with the embedded locale files.</param>
    /// <param name="errorParameters">Optional: reads the translation parameters of the package's errors.</param>
    /// <returns>These options, for chaining.</returns>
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
