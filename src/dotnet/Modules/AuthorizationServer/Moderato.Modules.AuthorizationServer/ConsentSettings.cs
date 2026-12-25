namespace Moderato.Modules.AuthorizationServer;

/// <summary>How the user is asked before an application connects: the settings of the platform and of each tenant
/// (<c>Moderato:AuthorizationServer:Consent</c>, ADR-0058). The strictest of the two counts.</summary>
public sealed class ConsentSettings
{
    /// <summary>The configuration section.</summary>
    public const string Section = $"{AuthorizationServerDefaults.SectionName}:Consent";

    /// <summary>Whether an answer is remembered. Required, no default.</summary>
    public ConsentMemory? Memory { get; set; }
}

/// <summary>Whether the user is asked again when an application connects again.</summary>
public enum ConsentMemory
{
    /// <summary>The user is asked every time.</summary>
    AlwaysAsk,

    /// <summary>Not asked again for the same application in the same tenant, until it asks for another permission
    /// group, a group gets other permissions, or its name or redirect addresses change.</summary>
    RememberUntilChanged,
}
