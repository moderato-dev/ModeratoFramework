namespace Moderato.Context;

/// <summary>The <see cref="WorkOrigin"/> of the current DI scope; in a message or job that of the work that sent
/// it.</summary>
public interface ICurrentOrigin
{
    /// <summary>The origin; <see cref="WorkOrigin.None"/> for system work.</summary>
    WorkOrigin Origin { get; }
}
