namespace Moderato.Jobs;

/// <summary>
/// Resolves the IANA time zone of a recurring job; Windows IDs are refused so a schedule means the same on every OS.
/// </summary>
internal static class JobTimeZones
{
    public static TimeZoneInfo Find(string ianaTimeZone, string paramName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ianaTimeZone, paramName);
        TimeZoneInfo zone;
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById(ianaTimeZone);
        }
        catch (Exception exception) when (exception is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            throw new ArgumentException(
                $"Unknown time zone '{ianaTimeZone}'; use an IANA ID (Europe/Brussels, Etc/UTC).",
                paramName,
                exception);
        }

        return zone.HasIanaId
            ? zone
            : throw new ArgumentException(
                $"'{ianaTimeZone}' is not an IANA time zone ID; use e.g. Europe/Brussels or Etc/UTC.",
                paramName);
    }
}
