using System.ComponentModel.DataAnnotations;

namespace Moderato.Modules.Settings.Infrastructure;

/// <summary>How an instance loads and follows the stored settings, section <see cref="SectionName"/>; validated on
/// start.</summary>
public sealed class SettingsRefreshOptions
{
    /// <summary>The configuration section.</summary>
    public const string SectionName = "Moderato:Settings:Refresh";

    /// <summary>Loads the stored values before the host starts and follows them. Off: a host without its database, such
    /// as the convention tests' one, starts on the values from code and configuration.</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>How often the instance asks the database whether another one changed a value. The instance that makes a
    /// change uses it at once.</summary>
    [Range(typeof(TimeSpan), "00:00:00.100", "01:00:00")]
    public TimeSpan Interval { get; set; } = TimeSpan.FromSeconds(5);
}
