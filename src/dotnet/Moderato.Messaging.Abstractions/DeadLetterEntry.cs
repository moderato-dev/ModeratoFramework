namespace Moderato.Messaging.Abstractions;

/// <summary>A message that will not be delivered any more, as the operator sees it. Carries no content: that is
/// <see cref="IDeadLetters.GetContentAsync"/>, so a separate permission can guard it.</summary>
/// <param name="Id">The ID within its <see cref="IDeadLetters"/>; opaque to the caller.</param>
/// <param name="Type">The wire type (<c>payments.payment-succeeded.v1</c>).</param>
/// <param name="At">When it died.</param>
/// <param name="Error">Why it died; can repeat field values, so show it with care.</param>
/// <param name="Attempts">The failed deliveries.</param>
/// <param name="Source">The publishing module or service.</param>
/// <param name="TenantId">The tenant of the message; <see langword="null"/> = host scope.</param>
public sealed record DeadLetterEntry(
    string Id,
    string Type,
    DateTimeOffset At,
    string Error,
    int Attempts,
    string Source,
    string? TenantId
);

/// <summary>The content of a dead letter.</summary>
/// <param name="Id">The ID of the <see cref="DeadLetterEntry"/>.</param>
/// <param name="Body">The message as UTF-8 JSON.</param>
public sealed record DeadLetterContent(
    string Id,
    string Body
);
