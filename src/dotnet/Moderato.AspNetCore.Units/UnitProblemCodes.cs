namespace Moderato.AspNetCore.Units;

/// <summary>The <c>code</c> of the Problem Details this package answers with (translation keys). A write in an archived
/// unit: <c>UnitArchivedException.Code</c>.</summary>
public static class UnitProblemCodes
{
    /// <summary>404: the request names a unit that does not exist in the tenant (or app).</summary>
    public const string UnitUnknown = "units.unknown";

    /// <summary>404: the endpoint works in a unit of a type (<c>RequireUnit</c>) and the request names none.</summary>
    public const string UnitRequired = "units.required";

    /// <summary>400: the request names two different units, for example one in the URL and another in a
    /// header.</summary>
    public const string UnitConflict = "units.conflict";

    /// <summary>403: the credential (a personal key) is limited to other units than the one the request names, or
    /// the request names none.</summary>
    public const string UnitNotAllowed = "units.credential-not-allowed";
}
