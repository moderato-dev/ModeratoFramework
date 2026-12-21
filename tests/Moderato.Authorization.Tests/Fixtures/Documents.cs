using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace Moderato.Authorization.Tests.Fixtures;

public sealed record Document(string OwnerId);

public static class DocumentOperations
{
    public static OperationAuthorizationRequirement Read { get; } = new() { Name = nameof(Read) };
}

/// <summary>The owner reads their document; a holder of <c>documents.read</c> reads every document.</summary>
public sealed class DocumentAuthorizationHandler : AuthorizationHandler<OperationAuthorizationRequirement, Document>
{
    public const string ReadEvery = "documents.read";

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, OperationAuthorizationRequirement requirement, Document resource)
    {
        if (context.User.HasPermission(ReadEvery) || string.Equals(
            context.User.FindUserId(),
            resource.OwnerId,
            StringComparison.Ordinal))
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}
