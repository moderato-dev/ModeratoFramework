using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Moderato.Http;

/// <summary>
/// Settings of one outbound client, bound from <c>Moderato:Http:Clients:{name}</c> and validated on start.
/// Resilience defaults follow ADR-0021.
/// </summary>
public sealed class ModeratoHttpClientOptions
{
    /// <summary>The configuration section of all clients; the client name is the next segment.</summary>
    public const string SectionName = "Moderato:Http:Clients";

    /// <summary>The service's base address. Required; <c>https</c> outside Development.</summary>
    [Required]
    public Uri? BaseAddress { get; set; }

    /// <summary>Limit for the whole call including every retry. Default 30 seconds.</summary>
    [Range(typeof(TimeSpan), "00:00:00.001", "01:00:00")]
    public TimeSpan TotalTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Limit for one attempt. Default 10 seconds; shorter than <see cref="TotalTimeout"/>.</summary>
    [Range(typeof(TimeSpan), "00:00:00.001", "01:00:00")]
    public TimeSpan AttemptTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Retries after the first attempt; 0 disables retrying. Default 3.</summary>
    [Range(0, 10)]
    public int MaxRetryAttempts { get; set; } = 3;

    /// <summary>Base of the exponential backoff (doubles per retry, with jitter). Default 500 ms.</summary>
    [Range(typeof(TimeSpan), "00:00:00.001", "00:10:00")]
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromMilliseconds(500);

    /// <summary>Share of failed calls (0 to 1] in the sampling window that opens the circuit. Default 0.5.</summary>
    [Range(0.01, 1.0)]
    public double CircuitBreakerFailureRatio { get; set; } = 0.5;

    /// <summary>Calls in the sampling window before the circuit can open. Default 10.</summary>
    [Range(2, 100_000)]
    public int CircuitBreakerMinimumThroughput { get; set; } = 10;

    /// <summary>
    /// The window failures are counted in; at least twice <see cref="AttemptTimeout"/>. Default 30 seconds.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:00.001", "01:00:00")]
    public TimeSpan CircuitBreakerSamplingDuration { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long the circuit stays open before a probe call. Default 15 seconds.</summary>
    [Range(typeof(TimeSpan), "00:00:00.001", "01:00:00")]
    public TimeSpan CircuitBreakerBreakDuration { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Internal services only: allow the ambient context headers
    /// (<see cref="HttpRequestMessageExtensions.WithContext"/>: user ID, tenant ID, audit scope, culture) and trace
    /// baggage. Default <see langword="false"/>: a third party receives the W3C <c>traceparent</c>
    /// and nothing else; those headers are removed before sending.
    /// </summary>
    public bool IsContextPropagated { get; set; }

    /// <summary>
    /// Add an <c>Idempotency-Key</c> to POST/PATCH requests that have none, so they may be retried; one key for all
    /// attempts. Default <see langword="false"/>: such calls are not retried unless the caller sets the key
    /// (<see cref="HttpRequestMessageExtensions.WithIdempotencyKey"/>).
    /// </summary>
    public bool IsIdempotencyKeyAdded { get; set; }
}

/// <summary>Validates the data annotations, https outside Development and the cross-field limits.</summary>
internal sealed class ModeratoHttpClientOptionsValidator(
    IHostEnvironment environment,
    string name
) : IValidateOptions<ModeratoHttpClientOptions>
{
    public ValidateOptionsResult Validate(string? optionsName, ModeratoHttpClientOptions options)
    {
        if (optionsName != name)
            return ValidateOptionsResult.Skip;

        var failures = new List<string>();
        var annotations = new List<ValidationResult>();
        if (!Validator.TryValidateObject(
            options,
            new ValidationContext(options),
            annotations,
            validateAllProperties: true))
            failures.AddRange(annotations.Select(result => $"Http client '{name}': {result.ErrorMessage}"));

        var address = options.BaseAddress;
        if (address is not null)
        {
            if (!address.IsAbsoluteUri)
                failures.Add($"Http client '{name}': BaseAddress must be an absolute URI.");
            else if (address.Scheme is not ("https" or "http"))
                failures.Add($"Http client '{name}': BaseAddress must use https.");
            else if (address.Scheme == "http" && !environment.IsDevelopment())
                failures.Add($"Http client '{name}': BaseAddress must use https outside Development.");
            else if (!string.IsNullOrEmpty(address.UserInfo))
                failures.Add(
                    $"Http client '{name}': BaseAddress must not contain credentials; use an authentication handler.");
        }

        if (options.AttemptTimeout >= options.TotalTimeout)
            failures.Add($"Http client '{name}': AttemptTimeout must be shorter than TotalTimeout.");
        if (options.CircuitBreakerSamplingDuration < options.AttemptTimeout + options.AttemptTimeout)
            failures.Add(
                $"Http client '{name}': CircuitBreakerSamplingDuration must be at least twice AttemptTimeout.");

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
