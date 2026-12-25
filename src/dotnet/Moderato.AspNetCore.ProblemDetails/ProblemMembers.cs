namespace Moderato.AspNetCore.ProblemDetails;

/// <summary>The extension members Moderato adds to Problem Details, as serialized.</summary>
public static class ProblemMembers
{
    /// <summary>The error code of a business error, e.g. <c>accounts.max-reached</c>.</summary>
    public const string Code = "code";

    /// <summary>The translation key of <c>detail</c>; equal to <see cref="Code"/>.</summary>
    public const string MessageKey = "messageKey";

    /// <summary>The typed parameters of the error by camelCase placeholder name.</summary>
    public const string Parameters = "parameters";

    /// <summary>The fields the problem is about, each with <c>field</c> (as in <c>errors</c>), <c>messageKey</c>,
    /// <c>parameters</c> and the translated <c>detail</c>: for a failed validation and a business rule alike.</summary>
    public const string FieldErrors = "fieldErrors";

    /// <summary>
    /// The trace id (W3C <c>traceparent</c> of the request); on every problem, the only extension of a 500.
    /// </summary>
    public const string TraceId = "traceId";

    /// <summary>
    /// The exception of a 500 (type, message, stack trace); only when enabled, by default in Development.
    /// </summary>
    public const string Exception = "exception";
}
