namespace Moderato.Modules.AuthorizationServer;

/// <summary>When the connections of applications end by themselves: the settings of the platform and of each tenant
/// (<c>Moderato:AuthorizationServer:Connections</c>, ADR-0058). The strictest of the two counts; the person has no
/// say.</summary>
public sealed class ConnectionSettings
{
    /// <summary>The configuration section.</summary>
    public const string Section = $"{AuthorizationServerDefaults.SectionName}:Connections";

    /// <summary>Whether another password, by the user or by an administrator, ends the connections of that user: the
    /// application must ask for access again. Default: yes.</summary>
    public bool IsEndedByPasswordChange { get; set; } = true;
}
