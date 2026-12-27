using Banking.Domain.Shared.SafeDepositBoxes;
using Moderato.Units.Primitives;

namespace Banking.Application.Contracts.SafeDepositBoxes.Responses;

/// <summary>A safe deposit box in a list over several branches.</summary>
public sealed record BoxListItem
{
    /// <summary>The box.</summary>
    public required SafeDepositBoxId Id { get; init; }

    /// <summary>The number on the box.</summary>
    /// <example>12</example>
    public required int Number { get; init; }

    /// <summary>The branch the box is in.</summary>
    public required UnitId BranchId { get; init; }
}
