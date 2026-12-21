using Moderato.Contracts;

namespace ModeratoModule.Application.Contracts.ModeratoArea;

/// <summary>
/// ModeratoFeature: a page of ModeratoArea; bound from the query string. Add the filters as properties.
/// </summary>
public sealed record ModeratoFeatureQuery : PageRequest;
