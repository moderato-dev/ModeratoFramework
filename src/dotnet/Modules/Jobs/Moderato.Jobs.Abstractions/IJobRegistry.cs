namespace Moderato.Jobs.Abstractions;

/// <summary>
/// The jobs the host's modules registered with <c>AddJob</c>; read by convention tests and tools. Nothing is scanned.
/// </summary>
public interface IJobRegistry
{
    /// <summary>The job names (<c>&lt;module&gt;.&lt;kebab-name&gt;</c>), in registration order.</summary>
    IReadOnlyList<string> JobNames { get; }
}
