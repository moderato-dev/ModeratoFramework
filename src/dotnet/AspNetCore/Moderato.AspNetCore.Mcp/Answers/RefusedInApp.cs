using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Moderato.AspNetCore.Endpoints;

namespace Moderato.AspNetCore.Mcp;

// The SDK drops why a call was refused. A user who has the permission, but not with a token, hears where it does work;
// who does not have it keeps the plain refusal.
internal static class RefusedInApp
{
    public static async Task<McpProtocolException?> FindAsync(MessageContext call, IMcpServerPrimitive? primitive)
    {
        if (primitive is null || call.User is not { } user)
            return null;

        var services = call.Services!;
        var policy = await AuthorizationPolicy.CombineAsync(
            services.GetRequiredService<IAuthorizationPolicyProvider>(),
            primitive.Metadata.OfType<IAuthorizeData>(),
            primitive.Metadata.OfType<AuthorizationPolicy>());
        var requirements = primitive.Metadata.OfType<IAuthorizationRequirementData>()
            .SelectMany(data => data.GetRequirements())
            .Concat(policy?.Requirements ?? []);
        var check = services.GetRequiredService<IAuthorizationHandlerContextFactory>()
            .CreateContext(requirements, user, call);
        foreach (var handler in await services.GetRequiredService<IAuthorizationHandlerProvider>()
            .GetHandlersAsync(check))
            await handler.HandleAsync(check);

        var reasons = check.FailureReasons.ToList();
        return check.PendingRequirements.Any()
            || reasons.Count == 0
            || reasons.Exists(reason => reason is not SignInInAppRequiredReason)
                ? null
                : new McpProtocolException(
                    ProblemText.ToJson(
                        [services.GetRequiredService<ProblemText>().OfCode(
                            ((SignInInAppRequiredReason)reasons[0]).Code,
                            field: null,
                            McpProblemCodes.FollowRule)]),
                    McpErrorCode.InvalidRequest);
    }

    // Around the authorization filters.
    public static McpRequestHandler<ReadResourceRequestParams, ReadResourceResult> OfResource(
        McpRequestHandler<ReadResourceRequestParams, ReadResourceResult> next) => async (read, cancellationToken) =>
    {
        try
        {
            return await next(read, cancellationToken);
        }
        catch (McpProtocolException refused) when (refused.ErrorCode == McpErrorCode.InvalidRequest)
        {
            if (await FindAsync(read, read.MatchedPrimitive) is { } inApp)
                throw inApp;

            throw;
        }
    };
}
