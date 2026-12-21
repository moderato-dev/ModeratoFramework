using Moderato.Results;

namespace Reservations.Domain.Shared.Seatings.Errors;

/// <summary>An order holds at most <see cref="SeatingConstants.MaxSeatsPerOrder"/> seats.</summary>
/// <param name="Requested">The seats asked for.</param>
/// <param name="Maximum">The maximum.</param>
public sealed record TooManySeatsError(int Requested, int Maximum) : RuleViolationError("seatings.too-many-seats");
