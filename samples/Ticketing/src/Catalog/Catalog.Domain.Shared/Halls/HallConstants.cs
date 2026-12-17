namespace Catalog.Domain.Shared.Halls;

/// <summary>Limits of a hall, shared by the domain, the contracts' data annotations and the EF Core configuration.</summary>
public static class HallConstants
{
    /// <summary>Maximum length of a hall's name.</summary>
    public const int NameMaxLength = 100;

    /// <summary>The most seats a hall holds.</summary>
    public const int MaxCapacity = 500;

    /// <summary>Maximum length of a zone's name.</summary>
    public const int ZoneNameMaxLength = 50;

    /// <summary>Maximum length of a row or seat label.</summary>
    public const int LabelMaxLength = 10;
}
