namespace Smoke.Domain.Shared;

/// <summary>
/// A module layer namespace: 'Shared' is a VB keyword, so this proves the SDK keeps CA1716 off namespaces.
/// </summary>
public static class Limits
{
    /// <summary>Longest name.</summary>
    public const int NameMaxLength = 200;
}
