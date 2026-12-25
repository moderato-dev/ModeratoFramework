using Moderato.Results;

namespace Moderato.Modules.Platform.Contracts;

/// <summary>No dead letter with this ID: it was replayed or discarded already, or never existed.</summary>
/// <param name="Id">The ID.</param>
public sealed record DeadLetterNotFoundError(string Id) : NotFoundError("platform.dead-letter-not-found");
