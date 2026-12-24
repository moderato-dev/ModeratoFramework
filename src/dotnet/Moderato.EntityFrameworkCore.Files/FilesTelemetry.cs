namespace Moderato.EntityFrameworkCore.Files;

/// <summary>Telemetry names of files. <c>Moderato.ServiceDefaults</c> collects the meter; alert the administrators on
/// both instruments.</summary>
public static class FilesTelemetry
{
    /// <summary>The meter.</summary>
    public const string MeterName = "Moderato.Files";

    /// <summary>Counter: uploads that hold malware.</summary>
    public const string InfectedInstrument = "moderato.files.infected";

    /// <summary>Counter: uploads the scanner did not judge before their deadline.</summary>
    public const string ScanFailedInstrument = "moderato.files.scan_failed";

    /// <summary>Tag: the module of the upload.</summary>
    public const string ModuleTag = "moderato.module";

    /// <summary>Tag: the purpose of the upload.</summary>
    public const string PurposeTag = "moderato.files.purpose";
}
