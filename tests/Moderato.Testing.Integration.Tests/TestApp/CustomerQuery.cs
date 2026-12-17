using Moderato.Contracts;

namespace Moderato.Testing.Integration.TestApp;

/// <summary>A paged search sent with HTTP QUERY.</summary>
public sealed record CustomerQuery : PageRequest
{
    public string? Search { get; init; }
}
