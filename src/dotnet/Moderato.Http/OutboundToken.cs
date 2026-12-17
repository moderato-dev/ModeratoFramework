namespace Moderato.Http;

/// <summary>An access token for one outbound call. The value is a secret: never log it.</summary>
/// <param name="Value">The token.</param>
/// <param name="Scheme">The <c>Authorization</c> scheme, <c>Bearer</c> by default.</param>
public sealed record OutboundToken(string Value, string Scheme = "Bearer")
{
    /// <inheritdoc />
    public override string ToString() => $"{Scheme} ***";

    /// <summary>The value is never part of the printed form.</summary>
    private bool PrintMembers(System.Text.StringBuilder builder)
    {
        builder.Append("Scheme = ").Append(Scheme).Append(", Value = ***");
        return true;
    }
}
