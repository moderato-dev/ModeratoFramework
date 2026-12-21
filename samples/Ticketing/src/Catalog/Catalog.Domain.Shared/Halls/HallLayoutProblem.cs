using System.Text.Json.Serialization;

namespace Catalog.Domain.Shared.Halls;

/// <summary>Why a hall layout is not valid (a <c>select</c> key in the translation).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HallLayoutProblem>))]
public enum HallLayoutProblem
{
    /// <summary>The layout has no seats at all.</summary>
    NoSeats,

    /// <summary>A zone without rows.</summary>
    EmptyZone,

    /// <summary>A row without seats.</summary>
    EmptyRow,

    /// <summary>A zone, row or seat label that is blank.</summary>
    BlankLabel,

    /// <summary>
    /// A zone name longer than <see cref="HallConstants.ZoneNameMaxLength"/>, or a row or seat label longer than
    /// <see cref="HallConstants.LabelMaxLength"/>.
    /// </summary>
    LabelTooLong,

    /// <summary>Two zones with the same name (case-insensitive).</summary>
    DuplicateZoneName,

    /// <summary>Two seats with the same label in the hall (case-insensitive).</summary>
    DuplicateSeatLabel,
}
