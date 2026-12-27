namespace Moderato.Hosting;

/// <summary>
/// The built web app the host serves and the environment its <c>/config.json</c> names (section <see cref="Section"/>,
/// ADR-0054), validated on start. Registered by <see cref="ModeratoFrontendExtensions.AddModeratoFrontend"/>.
/// </summary>
public sealed class ModeratoFrontendOptions
{
    /// <summary>The configuration section.</summary>
    public const string Section = "Moderato:Frontend";

    /// <summary>
    /// Folder with the built web app (<c>index.html</c>), relative to the content root. Default: <c>wwwroot</c> (a
    /// publish puts the build there), else <c>../web/app/dist</c> (<c>dotnet run</c> after <c>pnpm build</c>). No build
    /// there: the host serves the API only.
    /// </summary>
    public string? Path { get; set; }

    /// <summary>
    /// The environment the web app shows (<c>Acceptance</c>). Default: <c>IHostEnvironment.EnvironmentName</c>.
    /// </summary>
    public string? Environment { get; set; }

    /// <summary>
    /// The banner's short label (<c>ACC</c>), also the document title prefix. Default: the shell's label for the name.
    /// </summary>
    public string? EnvironmentLabel { get; set; }

    /// <summary>The banner's tone. Default: the shell's tone for the name.</summary>
    public EnvironmentTone? EnvironmentTone { get; set; }

    /// <summary>
    /// Shows or hides the banner. Default: the shell's rule (every environment but <c>Production</c>).
    /// </summary>
    public bool? IsEnvironmentBannerShown { get; set; }
}

/// <summary>The tone of the environment banner: the tones of the UI contract's <c>Alert</c>.</summary>
public enum EnvironmentTone
{
    /// <summary>Information.</summary>
    Info,

    /// <summary>Success.</summary>
    Success,

    /// <summary>Warning.</summary>
    Warning,

    /// <summary>Danger.</summary>
    Danger,
}
