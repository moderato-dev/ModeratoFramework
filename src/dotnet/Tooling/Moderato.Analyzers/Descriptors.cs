using Microsoft.CodeAnalysis;

namespace Moderato.Analyzers;

// Severity Warning: Moderato builds treat warnings as errors.
internal static class Descriptors
{

    private const string Category = "Moderato";

    public static readonly DiagnosticDescriptor DiscardedResult = new(
        DiagnosticIds.DiscardedResult,
        "Result is discarded",
        "'{0}' is discarded: handle its error or return it",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "A value of a type marked [MustUse] (Result, Result.Ok, Result.Fail) carries an error that must be handled. "
        + "Discarding it as a statement, with '_ =', or in a local that is never read loses the error.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.DiscardedResult));

    public static readonly DiagnosticDescriptor UncheckedResultValue = new(
        DiagnosticIds.UncheckedResultValue,
        "Result value is read without a success check",
        "'{0}' is read without a preceding IsFailure or IsSuccess check",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "Value throws on a failure. Return early ('if (x.IsFailure) return ...;'), read it inside 'if (x.IsSuccess)', "
        + "a ternary or after '&&', or use Match. Test projects are exempt.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.UncheckedResultValue));

    public static readonly DiagnosticDescriptor CatchAllErrorArm = new(
        DiagnosticIds.CatchAllErrorArm,
        "Catch-all arm in a switch over domain errors",
        "The arm '{0}' catches more than one case of '{1}': write one arm per case",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "A switch expression over an error union is only exhaustiveness-checked (CS8509) when every case has its own "
        + "arm. "
        + "A discard, var, base-type (DomainError, an error kind) or negated arm hides errors added later. "
        + "Exempt: a catch-all arm that only calls problems.From or MessageOutcome.From, which map every error by its "
            + "kind.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.CatchAllErrorArm));

    public static readonly DiagnosticDescriptor ErrorUnionSwitchStatement = new(
        DiagnosticIds.ErrorUnionSwitchStatement,
        "Switch statement over domain errors",
        "A switch statement over '{0}' is not checked for exhaustiveness: use a switch expression with one arm per "
        + "case",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "Switch statements are not checked for exhaustiveness, so an error added to the union would go unmapped.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.ErrorUnionSwitchStatement));

    public static readonly DiagnosticDescriptor InvalidResultErrorType = new(
        DiagnosticIds.InvalidResultErrorType,
        "Result error type is not a domain error",
        "'{0}' is not a DomainError-derived record or a union of them",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "TError of Result<TError> and Result<T, TError> is one specific DomainError or a union of them, so callers "
        + "know what to handle. "
        + "DomainError itself is too generic. Open type parameters are allowed. Test projects are exempt.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.InvalidResultErrorType));

    public static readonly DiagnosticDescriptor DomainErrorNotSealedRecord = new(
        DiagnosticIds.DomainErrorNotSealedRecord,
        "Domain error is not a sealed record",
        "'{0}' derives from DomainError and must be a sealed record",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "Domain errors are sealed records: value equality for tests, no hierarchies that a union switch could catch at "
        + "once.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.DomainErrorNotSealedRecord));

    public static readonly DiagnosticDescriptor DomainErrorWithoutKind = new(
        DiagnosticIds.DomainErrorWithoutKind,
        "Domain error has no error kind",
        "'{0}' derives from DomainError directly: derive from one error kind (NotFoundError, InvalidReferenceError, "
        + "StateConflictError, RuleViolationError, InvalidError, ConcurrencyError)",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "The kind says what went wrong in domain terms; a boundary maps it (problems.From: kind to status, "
        + "MessageOutcome.From: "
        + "kind to retry or reject) without knowing the specific error. Test projects are exempt.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.DomainErrorWithoutKind));

    public static readonly DiagnosticDescriptor BooleanName = new(
        DiagnosticIds.BooleanName,
        "Boolean name does not start with Is, Has, Can, Was or Had",
        "Boolean {0} '{1}' must start with Is, Has, Can, Was or Had",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "Booleans read as a question: IsBlocked, HasAccounts, CanOpenAccount, WasOnSale. Checked on properties, fields "
        + "and parameters; "
        + "overrides, interface implementations and 'disposing' are skipped.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.BooleanName));

    public static readonly DiagnosticDescriptor SystemClock = new(
        DiagnosticIds.SystemClock,
        "Use TimeProvider instead of the system clock",
        "'{0}' reads the system clock: use an injected TimeProvider",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "Time comes from TimeProvider only, so tests control it (FakeTimeProvider).",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.SystemClock));

    public static readonly DiagnosticDescriptor TestSystemClock = new(
        DiagnosticIds.TestSystemClock,
        "Real clock in a test",
        "'TimeProvider.System' in a test: use the fixture's fake clock, or suppress with the reason this test needs "
        + "real time",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "A store, token or schedule on the real clock next to a fixture's fixed fake clock breaks once the calendar "
        + "passes the "
        + "fake date. Tests take the fixture's FakeTimeProvider; a test that really needs real time (a background "
            + "processor "
        + "polling on wall-clock time) says so with a suppression and its justification.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.TestSystemClock));

    public static readonly DiagnosticDescriptor QueryableExposed = new(
        DiagnosticIds.QueryableExposed,
        "IQueryable is exposed",
        "'{0}' exposes IQueryable in {1}: return fully materialized results",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "Repositories (types named *Repository), domain ports (interfaces in <Module>.Domain) and public contracts "
        + "(<Module>.Application.Contracts) never take or return IQueryable: queries stay in the database project.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.QueryableExposed));

    public static readonly DiagnosticDescriptor ManualPaging = new(
        DiagnosticIds.ManualPaging,
        "Page with ToPagedResultAsync",
        "'{0}' pages a query by hand: use ToPagedResultAsync(request, projection, cancellationToken)",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "A read store that returns PagedResult<T> pages with ToPagedResultAsync "
        + "(Moderato.EntityFrameworkCore.Querying): "
        + "one count, one ordered page, projected in SQL.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.ManualPaging));

    public static readonly DiagnosticDescriptor SavesMoreThanOnce = new(
        DiagnosticIds.SavesMoreThanOnce,
        "One SaveChanges per use case",
        "'{0}' already saved: a use case has one SaveChanges",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "One use case = one SaveChanges of the module's DbContext (ADR-0021): a crash between two saves leaves half "
        + "the work. A change of another aggregate follows from an integration event; an aggregate created together with "
        + "the change is added to its own repository and stored by the same save (AddAggregate).",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.SavesMoreThanOnce));

    public static readonly DiagnosticDescriptor HandSerializedJson = new(
        DiagnosticIds.HandSerializedJson,
        "Let EF Core map it",
        "JsonSerializer.{0} in a persistence project: map the aggregate and its children with EF Core",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "EF Core maps the aggregate directly (ADR-0050): children are owned child tables (OwnsMany), a value list that "
        + "is never "
        + "queried is OwnsMany(...).ToJson() or a primitive collection. A JSON string column filled by hand has no "
            + "constraints "
        + "and skips audit, tenant and schema checks.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.HandSerializedJson));

    public static readonly DiagnosticDescriptor LayerReference = new(
        DiagnosticIds.LayerReference,
        "Forbidden layer reference",
        "'{0}' ({1}) must not reference '{2}' ({3})",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "Inside a module, dependencies point inwards: Domain.Shared <- Domain <- Application <- Infrastructure/Api <- "
        + "Module; "
        + "Application.Contracts sees only Domain.Shared.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.LayerReference),
        WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor ModuleReference = new(
        DiagnosticIds.ModuleReference,
        "Forbidden module reference",
        "'{0}' must not reference '{1}' of module '{2}': reference only its contracts, of the audit module nothing",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "Modules talk through contracts. Another module's Domain.Shared is allowed only as a dependency of its "
        + "Application.Contracts. A framework module (Moderato.Modules.*) is used through its .Contracts, the audit "
        + "module never: a module audits through Moderato.Auditing (ADR-0004).",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.ModuleReference),
        WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor DomainReference = new(
        DiagnosticIds.DomainReference,
        "Domain references an assembly that is not BCL-only",
        "'{0}' may only see BCL-only packages, but references '{1}'",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "Domain and Domain.Shared never load infrastructure, ASP.NET Core or EF Core. Allowed: the BCL and "
        + "Moderato.Results, "
        + "StronglyTypedValues, Domain and Contracts. An approved BCL-only package goes in "
            + "'moderato.domain_allowed_references' (.globalconfig).",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.DomainReference),
        WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor DomainSharedSeesDomain = new(
        DiagnosticIds.DomainSharedSeesDomain,
        "Domain.Shared references Moderato.Domain",
        "'{0}' must not see Moderato.Domain: reference Moderato.Results and Moderato.StronglyTypedValues instead of "
        + "Moderato.Layer.Domain",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "Domain.Shared holds constants, IDs and errors only; aggregates and domain events (Moderato.Domain) belong in "
        + "Domain.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.DomainSharedSeesDomain),
        WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor MessageTypeName = new(
        DiagnosticIds.MessageTypeName,
        "Message type is not <module>.<kebab-name>.v<n>",
        "'{0}' (the MessageType of {1}) is not <module>.<kebab-name>.v<n> (banking.account-opened.v1)",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "The wire name of an integration event starts with the publishing module's name, then one or more kebab-case "
        + "segments "
        + "and a version (ADR-0019). It is stored with every message: never rename it; a breaking body change is a new "
            + "type with the next version.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.MessageTypeName));

    public static readonly DiagnosticDescriptor RequiredValueObjectMember = new(
        DiagnosticIds.RequiredValueObjectMember,
        "Value object in a contract is not required",
        "'{0}' of {1} is a non-nullable {2} that is neither a constructor parameter nor required",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "System.Text.Json never calls a converter for an absent member: a value object it leaves out stays an "
        + "unvalidated default. "
        + "Make it a constructor parameter (positional record) or 'required'; optional is 'EmailAddress?' (ADR-0042).",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.RequiredValueObjectMember));

    public static readonly DiagnosticDescriptor EndpointHandlerNotInline = new(
        DiagnosticIds.EndpointHandlerNotInline,
        "Endpoint handler is not an inline lambda",
        "The handler '{0}' of {1} is not an inline lambda",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "An endpoint reads as one expression: route, binding and answer in the Map call. "
        + "Write the handler as a lambda: ([FromRoute] AccountId accountId, [FromServices] GetAccountHandler handler, "
            + "CancellationToken ct) => handler.HandleAsync(new GetAccountQuery(accountId), ct).ToOk().",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.EndpointHandlerNotInline));

    public static readonly DiagnosticDescriptor ImplicitBindingSource = new(
        DiagnosticIds.ImplicitBindingSource,
        "Endpoint parameter names no binding source",
        "'{0}' names no binding source: add [FromRoute], [FromQuery], [FromBody], [FromHeader], [FromServices] or "
        + "[AsParameters]",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "Inferred binding hides where a value comes from and changes when a type gains TryParse or a service "
        + "registration. "
        + "Exempt: CancellationToken, HttpContext, HttpRequest, HttpResponse, ClaimsPrincipal, form files, Stream, "
            + "PipeReader and types with a static BindAsync.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.ImplicitBindingSource));

    public static readonly DiagnosticDescriptor CommandNotAudited = new(
        DiagnosticIds.CommandNotAudited,
        "Command handler that saves is not audited",
        "'{0}' saves without an audit scope before it: "
        + "using var audit = audits.Begin(\"audit.<area>.<action>\", ...)",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "Every change carries the business action that caused it (ADR-0004): without a scope the audit trail shows "
        + "'audit.unscoped'. A handler whose caller begins the scope: suppress with the reason.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.CommandNotAudited));

    public static readonly DiagnosticDescriptor CreateWithoutIdempotencyKey = new(
        DiagnosticIds.CreateWithoutIdempotencyKey,
        "Endpoint that creates has no idempotency key",
        "'{0}' creates (201) without an idempotency key: add .RequireIdempotencyKey()",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "Clients retry (timeouts, double clicks): without a key the retry creates a second one (ADR-0021, ADR-0025). "
        + "A create that is unique by another value: suppress with the reason.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.CreateWithoutIdempotencyKey));

    public static readonly DiagnosticDescriptor RepeatedEffect = new(
        DiagnosticIds.RepeatedEffect,
        "Message handler or job repeats an effect",
        "'{0}' {1}: it runs at least once, so a second run repeats the effect",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "Messages and jobs are delivered at least once (ADR-0021). The inbox covers the handler's own save, not a "
        + "scheduled job or a call to another service: give those a key that is the same on every run "
        + "(MessageContext.MessageId, an ID of the message or the aggregate).",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.RepeatedEffect));

    public static readonly DiagnosticDescriptor MatchLayout = new(
        DiagnosticIds.MatchLayout,
        "Match call without named arguments on their own lines",
        "Match: name the arguments 'success:' and 'failure:', each on its own line, ')' on its own line",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "Two lambdas on one line hide which one runs on success. Write result.Match(\n    success: ...,\n    failure: "
        + "...\n).",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.MatchLayout));

    public static readonly DiagnosticDescriptor UnlistedError = new(
        DiagnosticIds.UnlistedError,
        "Returned error is not in the error type of the result",
        "'{0}' is not an error of '{1}': add it to the union, or return another error",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        "Every DomainError converts to a Result, so this compiles, and it throws when it runs. Return an error by its "
        + "own type, and the failure of another result directly: return saved.Failure.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.UnlistedError));

    public static readonly DiagnosticDescriptor LongErrorReturn = new(
        DiagnosticIds.LongErrorReturn,
        "Returned error in the long form",
        "Return {0}",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "An error converts to the result by itself: return new NotFound(id). Pass on the error of another result with "
        + "return saved.Failure; it also widens to a union with more errors.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.LongErrorReturn));

    public static readonly DiagnosticDescriptor PrimaryConstructorLayout = new(
        DiagnosticIds.PrimaryConstructorLayout,
        "Primary constructor not one parameter per line",
        "Primary constructor of '{0}': each parameter on its own line, ')' on its own line, then the base types one "
        + "per line",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "One dependency per line reads fast and adds one line to a diff. "
        + "A record with up to 3 parameters is not checked.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.PrimaryConstructorLayout));

    public static readonly DiagnosticDescriptor GuardClauseLayout = new(
        DiagnosticIds.GuardClauseLayout,
        "No blank line after a guard clause",
        "Add a blank line after the guard clause",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "A guard clause (an if without else that returns, throws, breaks or continues) ends a block of the method: "
        + "load, act, save are separated by a blank line.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.GuardClauseLayout));

    public static readonly DiagnosticDescriptor LineLength = new(
        DiagnosticIds.LineLength,
        "Line too long",
        "The line is {0} characters long; the maximum is {1}",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "A line fits in max_line_length (.editorconfig, default 120): wrap arguments, parameters or comments. "
        + "The content lines of a multi-line string are data and not checked.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.LineLength));

    public static readonly DiagnosticDescriptor OptionalFilter = new(
        DiagnosticIds.OptionalFilter,
        "Optional filter without WhereIf",
        "Optional filter: use '.WhereIf(<given>, <predicate>)'",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "One chain of .WhereIf(query.X is not null, r => r.X == query.X) shows every filter of a list; a condition on the "
        + "request inside the predicate also ends up in the SQL.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.OptionalFilter));

    public static readonly DiagnosticDescriptor InnerNullGuard = new(
        DiagnosticIds.InnerNullGuard,
        "Null guard inside the module",
        "'{0}' is not at the edge: remove the null guard, or declare the value nullable",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "Domain and application code trust nullable reference types. Null guards belong at the edge: endpoints, message "
        + "and job input, external clients.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.InnerNullGuard));

    public static readonly DiagnosticDescriptor MappingLocation = new(
        DiagnosticIds.MappingLocation,
        "Contract mapped outside the mappings class",
        "Map '{0}' in the static <Aggregate>Mappings class of the application",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "One <Aggregate>Mappings class per aggregate holds ToResponse() and ToListItem. Allowed elsewhere: an ID response "
        + "with at most one more value in the handler, and a computed row in the read store.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.MappingLocation));

    public static readonly DiagnosticDescriptor CommentLength = new(
        DiagnosticIds.CommentLength,
        "Comment too long",
        "The comment is {0} lines long; the maximum is {1}",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "No comment by default; one only for a hidden constraint, an invariant, a workaround (with its issue) or "
        + "surprising code, in at most two lines.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.CommentLength));

    public static readonly DiagnosticDescriptor XmlDocLocation = new(
        DiagnosticIds.XmlDocLocation,
        "XML doc outside the API contract",
        "Remove the XML doc: only the API contract has them",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        "XML docs become the OpenAPI document, so they belong to <Module>.Application.Contracts and the enums of "
        + "<Module>.Domain.Shared. Elsewhere the name says it.",
        HelpLinks.For("Moderato.Analyzers", DiagnosticIds.XmlDocLocation));
}
