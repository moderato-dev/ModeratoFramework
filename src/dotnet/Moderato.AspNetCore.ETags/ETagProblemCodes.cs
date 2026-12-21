namespace Moderato.AspNetCore.ETags;

/// <summary>The <c>code</c> of the Problem Details this package answers with (translation keys).</summary>
public static class ETagProblemCodes
{
    /// <summary>428: the endpoint requires <c>If-Match</c> and the request has none.</summary>
    public const string IfMatchRequired = "precondition.if-match-required";

    /// <summary>
    /// 400: <c>If-Match</c> is not exactly one strong version <c>ETag</c> (weak, <c>*</c>, a list, other text).
    /// </summary>
    public const string IfMatchInvalid = "precondition.if-match-invalid";
}
