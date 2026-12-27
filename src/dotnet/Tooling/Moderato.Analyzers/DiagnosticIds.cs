namespace Moderato.Analyzers;

/// <summary>Rule ids: <c>MOD</c> + area (hundreds) + rule. Suppressions: <c>MODS</c> + number.</summary>
public static class DiagnosticIds
{
    /// <summary>A <c>[MustUse]</c> value (a result) is discarded.</summary>
    public const string DiscardedResult = "MOD0101";

    /// <summary><c>Value</c> is read without a preceding success check.</summary>
    public const string UncheckedResultValue = "MOD0102";

    /// <summary>A switch expression over an error union has a catch-all arm.</summary>
    public const string CatchAllErrorArm = "MOD0103";

    /// <summary>A switch statement over an error union.</summary>
    public const string ErrorUnionSwitchStatement = "MOD0104";

    /// <summary>The error type of a result is not a domain error.</summary>
    public const string InvalidResultErrorType = "MOD0105";

    /// <summary>A domain error is not a sealed record.</summary>
    public const string DomainErrorNotSealedRecord = "MOD0106";

    /// <summary>A domain error derives from no error kind.</summary>
    public const string DomainErrorWithoutKind = "MOD0107";

    /// <summary>A <c>Match</c> call on a result without named arguments, each on its own line.</summary>
    public const string MatchLayout = "MOD0108";

    /// <summary>An error that becomes a result whose error type does not list it.</summary>
    public const string UnlistedError = "MOD0109";

    /// <summary>An error cast to its union, or <c>Error</c> of another result, returned as a result.</summary>
    public const string LongErrorReturn = "MOD0110";

    /// <summary>A boolean does not start with Is, Has, Can, Was or Had.</summary>
    public const string BooleanName = "MOD0201";

    /// <summary>The system clock is read instead of a <c>TimeProvider</c>.</summary>
    public const string SystemClock = "MOD0301";

    public const string TestSystemClock = "MOD0302";

    /// <summary>A repository, domain port or public contract exposes <c>IQueryable</c>.</summary>
    public const string QueryableExposed = "MOD0401";

    /// <summary>
    /// A method returning a <c>PagedResult&lt;T&gt;</c> pages a query by hand instead of with
    /// <c>ToPagedResultAsync</c>.
    /// </summary>
    public const string ManualPaging = "MOD0402";

    /// <summary>
    /// A module's EF Core infrastructure project serializes JSON by hand with <c>JsonSerializer</c> (ADR-0050).
    /// </summary>
    public const string HandSerializedJson = "MOD0403";

    /// <summary>An optional filter on a query without <c>WhereIf</c>.</summary>
    public const string OptionalFilter = "MOD0404";

    /// <summary>A use-case handler that can save more than once in one run (ADR-0021).</summary>
    public const string SavesMoreThanOnce = "MOD0405";

    /// <summary>A project references a layer of its own module it must not see.</summary>
    public const string LayerReference = "MOD0501";

    /// <summary>A project references another module's project other than its Application.Contracts.</summary>
    public const string ModuleReference = "MOD0502";

    /// <summary>Domain or Domain.Shared references an assembly that is not BCL-only.</summary>
    public const string DomainReference = "MOD0503";

    /// <summary>Domain.Shared references Moderato.Domain.</summary>
    public const string DomainSharedSeesDomain = "MOD0504";

    /// <summary>A null guard in the domain or application of a module instead of at its edge.</summary>
    public const string InnerNullGuard = "MOD0505";

    /// <summary>A contract mapped outside the <c>&lt;Aggregate&gt;Mappings</c> class of the application.</summary>
    public const string MappingLocation = "MOD0506";

    /// <summary>
    /// The <c>MessageType</c> of an integration event is not <c>&lt;module&gt;.&lt;kebab-name&gt;.v&lt;n&gt;</c>.
    /// </summary>
    public const string MessageTypeName = "MOD0601";

    /// <summary>A message handler or job starts an effect a second run cannot recognise.</summary>
    public const string RepeatedEffect = "MOD0602";

    public const string RequiredValueObjectMember = "MOD0701";

    /// <summary>The handler of a <c>Map*</c> call in an <c>IEndpoint</c> is not an inline lambda.</summary>
    public const string EndpointHandlerNotInline = "MOD0801";

    /// <summary>A parameter of an endpoint handler names no binding source.</summary>
    public const string ImplicitBindingSource = "MOD0802";

    /// <summary>An endpoint that writes has no <c>.Audited(...)</c>.</summary>
    public const string WriteEndpointNotAudited = "MOD0803";

    /// <summary>An endpoint that answers 201 Created has no <c>.RequireIdempotencyKey()</c>.</summary>
    public const string CreateWithoutIdempotencyKey = "MOD0804";

    /// <summary>
    /// A primary constructor that does not put each parameter, the <c>)</c> and each base type on its own line.
    /// </summary>
    public const string PrimaryConstructorLayout = "MOD0901";

    /// <summary>A guard clause without a blank line after it.</summary>
    public const string GuardClauseLayout = "MOD0902";

    /// <summary>A line longer than <c>max_line_length</c> (default 120).</summary>
    public const string LineLength = "MOD0903";

    /// <summary>A comment of more than two lines.</summary>
    public const string CommentLength = "MOD0904";

    /// <summary>An XML doc outside the API contract.</summary>
    public const string XmlDocLocation = "MOD0905";

    /// <summary>Suppresses CA1815 (equality on value types) on a <c>union</c>.</summary>
    public const string UnionEqualitySuppression = "MODS0001";

    /// <summary>Suppresses CA2225 (named alternate) on a conversion operator inside a <c>union</c>.</summary>
    public const string UnionOperatorSuppression = "MODS0002";

    /// <summary>
    /// Suppresses CA1034 (nested visible type) on a domain error nested in a static <c>*Errors</c> class.
    /// </summary>
    public const string NestedErrorSuppression = "MODS0003";
}
