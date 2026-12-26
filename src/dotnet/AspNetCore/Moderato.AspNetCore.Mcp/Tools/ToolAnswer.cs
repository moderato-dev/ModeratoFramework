using System.Collections;
using System.Reflection;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Protocol;
using Moderato.Contracts;
using Moderato.Results;

namespace Moderato.AspNetCore.Mcp;

// What a tool answers with, read from its return type.
internal static class ToolAnswer
{
    // Null: plain text, content the tool makes itself, or nothing.
    public static Type? TypeOf(MethodInfo method)
    {
        var type = method.ReturnType;
        if (type.IsGenericType && type.GetGenericTypeDefinition() is var task
            && (task == typeof(Task<>) || task == typeof(ValueTask<>)))
            type = type.GetGenericArguments()[0];
        if (type.IsGenericType && type.GetGenericTypeDefinition() is var result)
        {
            if (result == typeof(Result<>))
                return typeof(Done);

            if (result == typeof(Result<,>))
                type = type.GetGenericArguments()[0];
        }

        return type == typeof(void) || type == typeof(Task) || type == typeof(ValueTask) || type == typeof(string)
            || IsContent(type)
                ? null
                : type;
    }

    public static void RequirePaging(MethodInfo method, Type answer)
    {
        var isPage = answer.IsGenericType && answer.GetGenericTypeDefinition() == typeof(PagedResult<>);
        var takesPage = method.GetParameters().Any(
            parameter => typeof(PageRequest).IsAssignableFrom(parameter.ParameterType) || parameter.Name == "page");
        if ((isPage && takesPage) || (!isPage && !IsList(answer)))
            return;

        throw new InvalidOperationException(
            $"{method.ReflectedType?.Name}.{method.Name} answers with a list: return PagedResult<T> and take a "
            + "PageRequest, so an AI client knows there is more and can ask for it.");
    }

    private static bool IsList(Type type) =>
        type != typeof(byte[])
        && !typeof(IDictionary).IsAssignableFrom(type)
        && (typeof(IEnumerable).IsAssignableFrom(type)
            || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IAsyncEnumerable<>)))
        && !type.GetInterfaces().Append(type).Any(candidate => candidate.IsGenericType
            && candidate.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>));

    private static bool IsContent(Type type) =>
        typeof(CallToolResult).IsAssignableFrom(type) || IsBlock(type)
        || type.GetInterfaces().Append(type).Any(candidate => candidate.IsGenericType
            && candidate.GetGenericTypeDefinition() == typeof(IEnumerable<>)
            && IsBlock(candidate.GetGenericArguments()[0]));

    private static bool IsBlock(Type type) =>
        typeof(ContentBlock).IsAssignableFrom(type) || typeof(AIContent).IsAssignableFrom(type);
}
