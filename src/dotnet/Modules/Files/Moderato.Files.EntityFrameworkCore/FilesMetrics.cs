using System.Diagnostics.Metrics;

namespace Moderato.Files.EntityFrameworkCore;

internal sealed class FilesMetrics : IDisposable
{
    private readonly Meter _meter;
    private readonly bool _isOwnMeter;
    private readonly Counter<long> _infected;
    private readonly Counter<long> _scanFailed;

    public FilesMetrics(IMeterFactory? meterFactory)
    {
        _isOwnMeter = meterFactory is null;
        _meter = meterFactory?.Create(FilesTelemetry.MeterName) ?? new Meter(FilesTelemetry.MeterName);
        _infected = _meter.CreateCounter<long>(
            FilesTelemetry.InfectedInstrument,
            "{file}",
            "Uploads that hold malware.");
        _scanFailed = _meter.CreateCounter<long>(
            FilesTelemetry.ScanFailedInstrument,
            "{file}",
            "Uploads the scanner did not judge before their deadline.");
    }

    public void Infected(FileRow file) => Count(_infected, file);

    public void ScanFailed(FileRow file) => Count(_scanFailed, file);

    public void Dispose()
    {
        if (_isOwnMeter)
            _meter.Dispose();
    }

    private static void Count(Counter<long> counter, FileRow file) =>
        counter.Add(1, new(FilesTelemetry.ModuleTag, file.Module), new(FilesTelemetry.PurposeTag, file.Purpose));
}
