using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Moderato.Analyzers.Messaging;

/// <summary>
/// MOD0602: an <c>IIntegrationEventHandler&lt;T&gt;</c> or <c>IJob&lt;T&gt;</c> starts an effect outside its save that
/// a second run cannot recognise: a job scheduled without a deduplication key, or an idempotency or deduplication key
/// that is new on every run.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RepeatedEffectAnalyzer : DiagnosticAnalyzer
{
    private const string Jobs = "Moderato.Jobs.Abstractions.";
    private const string KeyParameter = "idempotencyKey";

    private static readonly string[] RepeatedTypes =
        ["Moderato.Messaging.Abstractions.IIntegrationEventHandler`1", Jobs + "IJob`1"];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.RepeatedEffect);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            ImmutableArray<INamedTypeSymbol> repeated =
                [.. RepeatedTypes.Select(start.Compilation.GetTypeByMetadataName).OfType<INamedTypeSymbol>()];
            if (repeated.IsEmpty || CompilationKinds.IsTestProject(start.Compilation))
                return;

            var types = new KnownTypes(start.Compilation);
            start.RegisterOperationAction(c => Analyze(c, repeated, types), OperationKind.Invocation);
        });
    }

    private static void Analyze(
        OperationAnalysisContext context, ImmutableArray<INamedTypeSymbol> repeated, KnownTypes types)
    {
        if (context.ContainingSymbol.ContainingType is not { } type || !type.AllInterfaces.Any(
            contract => repeated.Contains(contract.OriginalDefinition, SymbolEqualityComparer.Default)))
            return;

        var call = (IInvocationOperation)context.Operation;
        if (types.ProblemOf(call) is { } problem)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.RepeatedEffect,
                call.Syntax is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access }
                    ? access.Name.GetLocation()
                    : call.Syntax.GetLocation(),
                type.Name,
                problem));
        }
    }

    private sealed class KnownTypes(
        Compilation compilation
    )
    {
        private const string NoDeduplicationKey = "schedules a job without a deduplication key";
        private const string NewDeduplicationKey = "makes a new deduplication key on every run";

        private readonly INamedTypeSymbol? _scheduler = compilation.GetTypeByMetadataName(Jobs + "IJobScheduler");

        private readonly INamedTypeSymbol? _schedulerExtensions = compilation.GetTypeByMetadataName(
            Jobs + "JobSchedulerExtensions");

        private readonly INamedTypeSymbol? _jobOptions = compilation.GetTypeByMetadataName(Jobs + "JobOptions");

        private readonly INamedTypeSymbol? _outbound = compilation.GetTypeByMetadataName(
            "Moderato.Http.HttpRequestMessageExtensions");

        private readonly INamedTypeSymbol? _guid = compilation.GetTypeByMetadataName("System.Guid");

        public string? ProblemOf(IInvocationOperation call)
        {
            var method = call.TargetMethod;
            if (method.Name is "ScheduleAsync" or "EnqueueAsync"
                && (Is(method.ContainingType, _scheduler) || Is(method.ContainingType, _schedulerExtensions)))
                return ProblemOfOptions(call);

            if (method.Name == "Deduplicate" && Is(method.ContainingType, _jobOptions))
                return call.Arguments.Any(argument => IsNew(argument.Value)) ? NewDeduplicationKey : null;

            var isOutbound = method.Name == "WithIdempotencyKey" && Is(method.ContainingType, _outbound);
            return call.Arguments.Any(argument =>
                (isOutbound && argument.Parameter?.Name == "key" && IsMissing(argument))
                || (IsKey(argument.Parameter, isOutbound) && IsNew(argument.Value)))
                    ? "makes a new idempotency key on every run"
                    : null;
        }

        private static bool IsKey(IParameterSymbol? parameter, bool isOutbound) =>
            (isOutbound && parameter?.Name == "key")
            || string.Equals(parameter?.Name, KeyParameter, StringComparison.OrdinalIgnoreCase);

        private static bool IsMissing(IArgumentOperation argument) =>
            argument.ArgumentKind == ArgumentKind.DefaultValue
            || argument.Value.ConstantValue is { HasValue: true, Value: null };

        private string? ProblemOfOptions(IInvocationOperation call) =>
            call.Arguments.FirstOrDefault(argument => Is(argument.Parameter?.Type, _jobOptions)) is { } options
                ? ProblemOfOptions(options.Value, ImmutableHashSet.Create<ILocalSymbol>(SymbolEqualityComparer.Default))
                : NoDeduplicationKey;

        // Options from elsewhere (a parameter, a method) count as options with a key. A new key in Deduplicate(...) is
        // reported there. A local is not followed again inside itself: code that does not compile can
        // have a local that reads itself.
        private string? ProblemOfOptions(IOperation? options, ImmutableHashSet<ILocalSymbol> followed) => options switch
        {
            IConversionOperation conversion => ProblemOfOptions(conversion.Operand, followed),
            IPropertyReferenceOperation { Property: { Name: "Default" } property }
                when Is(property.ContainingType, _jobOptions) => NoDeduplicationKey,
            IObjectCreationOperation creation => ProblemOfKey(creation.Initializer, NoDeduplicationKey),
            IWithOperation copy => ProblemOfKey(copy.Initializer, ProblemOfOptions(copy.Operand, followed)),
            IConditionalOperation choice =>
                ProblemOfOptions(choice.WhenTrue, followed) ?? ProblemOfOptions(choice.WhenFalse, followed),
            ILocalReferenceOperation local when !followed.Contains(local.Local) && !IsAssignedAgain(local) =>
                ProblemOfOptions(InitializerOf(local), followed.Add(local.Local)),
            _ => null,
        };

        private string? ProblemOfKey(IObjectOrCollectionInitializerOperation? initializer, string? withoutKey)
        {
            var key = initializer?.Initializers.OfType<ISimpleAssignmentOperation>().FirstOrDefault(
                assignment => assignment.Target is IPropertyReferenceOperation
                {
                    Property.Name: "DeduplicationKey"
                })?.Value;
            if (key is null)
                return withoutKey;

            if (key.ConstantValue is { HasValue: true, Value: null })
                return NoDeduplicationKey;

            return IsNew(key) ? NewDeduplicationKey : null;
        }

        private static bool IsAssignedAgain(ILocalReferenceOperation local)
        {
            IOperation root = local;
            while (root.Parent is { } parent)
                root = parent;

            return root.Descendants().OfType<IAssignmentOperation>().Any(
                assignment => assignment.Target is ILocalReferenceOperation target
                    && SymbolEqualityComparer.Default.Equals(target.Local, local.Local));
        }

        // A Guid.NewGuid() or <Id>.New() in the value, or in the initializer of a local it reads.
        private bool IsNew(IOperation value) =>
            value.DescendantsAndSelf().Any(operation => operation switch
            {
                IInvocationOperation call => IsNewId(call.TargetMethod),
                ILocalReferenceOperation local => InitializerOf(local) is { } initializer
                    && initializer.DescendantsAndSelf().OfType<IInvocationOperation>().Any(
                        call => IsNewId(call.TargetMethod)),
                _ => false,
            });

        private bool IsNewId(IMethodSymbol method) =>
            method.IsStatic
            && (Is(method.ContainingType, _guid)
                ? method.Name is "NewGuid" or "CreateVersion7"
                : method.Name == "New" && Is(method.ReturnType, method.ContainingType));

        private static IOperation? InitializerOf(ILocalReferenceOperation local) =>
            local.Local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is VariableDeclaratorSyntax
            {
                Initializer.Value: { } value
            }
                ? local.SemanticModel?.GetOperation(value)
                : null;

        private static bool Is(ITypeSymbol? type, INamedTypeSymbol? expected) =>
            expected is not null && SymbolEqualityComparer.Default.Equals(type, expected);
    }
}
