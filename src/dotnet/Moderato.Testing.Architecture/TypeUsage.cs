using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

namespace Moderato.Testing.Architecture;

// A constant is copied into the code that uses it: its declaring type does not show.
internal static class TypeUsage
{
    private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
        | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private const byte TwoByteOpCode = 0xFE;

    private static readonly OperandType[] MemberOperands =
        [OperandType.InlineMethod, OperandType.InlineField, OperandType.InlineType, OperandType.InlineTok];

    private static readonly Dictionary<short, OpCode> Codes = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(code => code.Value);

    public static IEnumerable<Type> Of(Type type) => Direct(type).SelectMany(Parts).Distinct();

    // Calls in lambdas and async methods included: they compile to nested types.
    public static IEnumerable<MethodBase> Calls(Type type) =>
        type.GetMethods(Declared).Cast<MethodBase>()
            .Concat(type.GetConstructors(Declared))
            .SelectMany(CallsOf)
            .Concat(type.GetNestedTypes(BindingFlags.NonPublic).SelectMany(Calls));

    // What one method calls, also through its lambdas, its async body and other methods of its assembly.
    public static IEnumerable<MethodBase> CallsFrom(MethodBase start)
    {
        var found = new HashSet<MethodBase>();
        var open = new Stack<MethodBase>([start]);
        while (open.TryPop(out var method))
        {
            var body = method.GetCustomAttribute<StateMachineAttribute>() is { } compiled
                ? compiled.StateMachineType.GetMethods(Declared).SelectMany(CallsOf)
                : CallsOf(method);
            foreach (var call in body.Where(found.Add).Where(call => call.Module == start.Module))
                open.Push(call);
        }

        return found;
    }

    // The text constants in the same bodies as Calls; a constant of another class is copied into them.
    public static IEnumerable<string> Strings(Type type) =>
        type.GetMethods(Declared).Cast<MethodBase>()
            .Concat(type.GetConstructors(Declared))
            .SelectMany(method => Tokens(BodyOf(method), OperandType.InlineString).Select(method.Module.ResolveString))
            .Concat(type.GetNestedTypes(BindingFlags.NonPublic).SelectMany(Strings));

    // A lambda or an async method compiles to a nested type.
    public static Type Outermost(Type type)
    {
        var outer = type;
        while (outer.DeclaringType is { } declaring)
            outer = declaring;

        return outer;
    }

    private static IEnumerable<Type?> Direct(Type type) =>
    [
        type.BaseType,
        .. type.GetInterfaces(),
        .. type.IsGenericTypeDefinition ? type.GetGenericArguments().SelectMany(Constraints) : [],
        .. type.GetFields(Declared).Select(field => field.FieldType),
        .. type.GetMethods(Declared).SelectMany(OfMethod),
        .. type.GetConstructors(Declared).SelectMany(OfMethod),
    ];

    private static Type[] Constraints(Type parameter) => parameter.GetGenericParameterConstraints();

    private static IEnumerable<Type?> OfMethod(MethodBase method) =>
    [
        (method as MethodInfo)?.ReturnType,
        .. method.GetParameters().Select(parameter => parameter.ParameterType),
        .. method.IsGenericMethodDefinition ? method.GetGenericArguments().SelectMany(Constraints) : [],
        .. OfBody(method),
    ];

    private static IEnumerable<Type?> OfBody(MethodBase method)
    {
        if (method.GetMethodBody() is not { } body)
            return [];

        return
        [
            .. body.LocalVariables.Select(local => local.LocalType),
            .. body.ExceptionHandlingClauses
                .Where(clause => clause.Flags == ExceptionHandlingClauseOptions.Clause)
                .Select(clause => clause.CatchType),
            .. Tokens(BodyOf(method), MemberOperands).SelectMany(token => OfToken(method, token)),
        ];
    }

    private static IEnumerable<MethodBase> CallsOf(MethodBase method) =>
        Tokens(BodyOf(method), MemberOperands)
            .Select(token => Resolve(method, token))
            .OfType<MethodBase>();

    private static MemberInfo? Resolve(MethodBase method, int token)
    {
        var typeArguments = method.DeclaringType is { IsGenericType: true } type ? type.GetGenericArguments() : null;
        var methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
        return method.Module.ResolveMember(token, typeArguments, methodArguments);
    }

    private static IEnumerable<Type?> OfToken(MethodBase method, int token) =>
        Resolve(method, token) switch
        {
            Type used => [used],
            FieldInfo field => [field.DeclaringType, field.FieldType],
            MethodInfo { IsGenericMethod: true } call =>
                [call.DeclaringType, call.ReturnType, .. call.GetGenericArguments()],
            MethodInfo call => [call.DeclaringType, call.ReturnType],
            { } member => [member.DeclaringType],
            null => [],
        };

    private static byte[] BodyOf(MethodBase method) => method.GetMethodBody()?.GetILAsByteArray() ?? [];

    private static IEnumerable<int> Tokens(byte[] il, params OperandType[] operands)
    {
        var position = 0;
        while (position < il.Length)
        {
            var code = il[position] == TwoByteOpCode
                ? Codes[(short)((TwoByteOpCode << 8) | il[position + 1])]
                : Codes[il[position]];
            position += code.Size;
            if (operands.Contains(code.OperandType))
                yield return BitConverter.ToInt32(il, position);

            position += OperandSize(code.OperandType, il, position);
        }
    }

    private static int OperandSize(OperandType operand, byte[] il, int position) => operand switch
    {
        OperandType.InlineNone => 0,
        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
        OperandType.InlineVar => 2,
        OperandType.InlineI8 or OperandType.InlineR => 8,
        OperandType.InlineSwitch => 4 + (4 * BitConverter.ToInt32(il, position)),
        _ => 4,
    };

    private static IEnumerable<Type> Parts(Type? type)
    {
        if (type is null || type.IsGenericParameter)
            return [];

        if (type.HasElementType)
            return Parts(type.GetElementType());

        return type.IsGenericType
            ? [type.GetGenericTypeDefinition(), .. type.GetGenericArguments().SelectMany(Parts)]
            : [type];
    }
}
