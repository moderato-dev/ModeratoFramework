namespace ModeratoApp.Worker;

public sealed class WorkerOptions
{
    public const string Section = "Worker";

    // Null: no health probe; 0 = any free port (tests).
    public int? HealthPort { get; set; }
}
