using Moderato.Results;

namespace Moderato.AspNetCore.Mcp;

// Argument: null for an error about the call as a whole.
internal sealed record ArgumentError(DomainError Error, string? Argument);
