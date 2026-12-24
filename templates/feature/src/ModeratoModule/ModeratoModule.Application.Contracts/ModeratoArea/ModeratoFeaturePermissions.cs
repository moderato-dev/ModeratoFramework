namespace ModeratoModule.Application.Contracts.ModeratoArea;

/// <summary>
/// The permission that allows ModeratoFeature (authorization policy and <c>permission</c> claim value).
/// </summary>
public static class ModeratoFeaturePermissions
{
    /// <summary>
    /// The permission: <c>&lt;module&gt;.&lt;area&gt;.&lt;action&gt;</c>, the action without the area noun (ADR-0039);
    /// its category is <c>moderato-module.moderato-area</c>. Listed in <c>ModeratoModulePermissions.All</c>.
    /// </summary>
    public const string Required = "moderato-module.moderato-area.moderato-action";
}
