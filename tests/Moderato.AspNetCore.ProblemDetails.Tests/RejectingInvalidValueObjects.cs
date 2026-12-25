using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Moderato.AspNetCore.ProblemDetails.Tests.Fixtures;
using Moderato.StronglyTypedValues;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.ProblemDetails.Tests;

/// <summary>
/// A value object in a JSON body validates at the edge: an invalid value is a 400 validation problem whose
/// <c>errors</c>
/// key is the JSON path of the field and whose message is the error's translation (ADR-0042).
/// </summary>
public sealed class RejectingInvalidValueObjects : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        _app = await BankingApi.StartAsync(
            app => app.MapPost(
                "/banking/accounts/renames",
                (RenameAccountRequest request) => TypedResults.Ok(request)));
        _client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task Invalid_value_is_a_validation_problem_naming_the_field_with_the_translated_error()
    {
        using var response = await PostAsync("""{"name":"   ","holder":{"name":"Ada"}}""");

        var problem = await response.AssertValidationProblemAsync("name");
        Assert.Equal(["The account name is required."], problem.Errors["name"]);
        Assert.Equal("accounts.name-invalid", problem.Extensions["code"]?.ToString());
        Assert.Equal(
            """[{"field":"name","messageKey":"accounts.name-invalid","parameters":"""
            + """{"reason":"empty"},"detail":"The account name is required."}]""",
            problem.Extensions["fieldErrors"]?.ToString());
    }

    [Fact]
    public async Task Nested_field_is_named_by_its_json_path()
    {
        using var response = await PostAsync("""{"name":"Holiday","holder":{"name":"This name is far too long"}}""");

        var problem = await response.AssertValidationProblemAsync("holder.name");
        Assert.Equal(["The account name is too long."], problem.Errors["holder.name"]);
    }

    [Fact]
    public async Task Valid_values_reach_the_handler_normalized()
    {
        using var response = await PostAsync("""{"name":" Holiday ","holder":{"name":"Ada"}}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(
            "\"name\":\"Holiday\"",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Other_unreadable_bodies_stay_a_plain_400_problem()
    {
        using var response = await PostAsync("""{"name":5}""");

        await response.AssertProblemAsync(HttpStatusCode.BadRequest);
    }

    private async Task<HttpResponseMessage> PostAsync(string json)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        return await _client.PostAsync(
            new Uri("/banking/accounts/renames", UriKind.Relative),
            content,
            TestContext.Current.CancellationToken);
    }
}

/// <summary>An account name: trimmed, 1 to 20 characters.</summary>
[ValueObject<string>]
public readonly partial record struct AccountName
{
    private static InvalidAccountNameError? Validate(string value) => value switch
    {
        "" => new InvalidAccountNameError(AccountNameProblem.Empty),
        { Length: > 20 } => new InvalidAccountNameError(AccountNameProblem.TooLong),
        _ => null,
    };

    private static string Normalize(string value) => value.Trim();
}

public sealed record RenameAccountRequest(AccountName Name, AccountHolder Holder);

public sealed record AccountHolder(AccountName Name);
