namespace Ticketing.Host;

public sealed class WebHostOptions
{
    public const string Section = "Host";
    public bool IsJobsWorkerEnabled { get; set; } = true;

    public static WebHostOptions Read(IConfiguration configuration) =>
        configuration.GetSection(Section).Get<WebHostOptions>() ?? new();
}
