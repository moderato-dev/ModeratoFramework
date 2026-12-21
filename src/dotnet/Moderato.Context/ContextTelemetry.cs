namespace Moderato.Context;

/// <summary>
/// Telemetry names of the context propagation. Add <see cref="ActivitySourceName"/> to the OpenTelemetry tracer.
/// </summary>
public static class ContextTelemetry
{
    /// <summary>The activity source that starts the activity of a restored trace.</summary>
    public const string ActivitySourceName = "Moderato.Context";

    /// <summary>The name of that activity: a child of the captured trace, parent of the handler's activities.</summary>
    public const string RestoreActivityName = "context.restore";
}
