using Microsoft.AspNetCore.Http;

namespace Moderato.Idempotency.AspNetCore.Tests;

/// <summary>
/// The handler of the create endpoint under test: counts its runs and answers what the test arranges.
/// </summary>
internal sealed class Accounts
{
    private int _runs;

    public int Runs => _runs;

    /// <summary>What the next run answers; default 201 with <c>Location</c> and <c>ETag</c>.</summary>
    public Func<long, OpenAccountRequest, Task<IResult>> Next { get; set; } = Created;

    public Task<IResult> OpenAsync(long customerId, OpenAccountRequest request)
    {
        Interlocked.Increment(ref _runs);
        return Next(customerId, request);
    }

    public static Task<IResult> Created(long customerId, OpenAccountRequest request)
    {
        var accountId = Guid.CreateVersion7();
        return Task.FromResult<IResult>(
            new CreatedWithETag($"/accounts/{accountId}", new OpenAccountResponse(accountId, request.Name)));
    }

    public static Task<IResult> Status(int status) =>
        Task.FromResult<IResult>(
            TypedResults.Problem(
                statusCode: status,
                extensions: new Dictionary<string, object?> { ["code"] = $"test.{status}" }));

    private sealed class CreatedWithETag(
        string location,
        OpenAccountResponse response
    ) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.Headers.ETag = "\"1\"";
            httpContext.Response.Headers["X-Not-Replayed"] = "yes";
            return TypedResults.Created(location, response).ExecuteAsync(httpContext);
        }
    }
}

internal sealed record OpenAccountRequest(string Name);

internal sealed record OpenAccountResponse(Guid AccountId, string Name);
