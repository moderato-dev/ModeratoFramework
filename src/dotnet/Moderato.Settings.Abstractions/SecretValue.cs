namespace Moderato.Settings.Abstractions;

/// <summary>A new secret on its way to the secret store. Its text shows only through <see cref="Reveal"/>, not in a log
/// or in JSON.</summary>
/// <param name="value">The secret.</param>
public sealed class SecretValue(
    string value
)
{
    /// <summary>The secret itself, for the secret store.</summary>
    public string Reveal() => value;

    /// <inheritdoc />
    public override string ToString() => "***";
}
