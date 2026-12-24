using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Moderato.AspNetCore.ProblemDetails.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.ProblemDetails.Tests;

/// <summary>
/// A body that cannot be read names its field in every environment: Development answers like Production and only
/// adds the exception.
/// </summary>
public sealed class RejectingUnreadableBodies
{
    [Theory]
    [InlineData("Development", """{"seats":"many","correction":"Closest"}""", "$.seats")]
    [InlineData("Development", """{"seats":4,"correction":"Nearest"}""", "$.correction")]
    [InlineData("Development", """{"seats":""", "$.seats")]
    [InlineData("Production", """{"seats":"many","correction":"Closest"}""", "$.seats")]
    [InlineData("Production", """{"seats":4,"correction":"Nearest"}""", "$.correction")]
    public async Task Wrong_value_names_its_field(string environment, string json, string field)
    {
        await using var app = await StartAsync(environment);

        using var response = await PutAsync(app, json);

        var problem = await response.AssertValidationProblemAsync(field);
        Assert.Equal(["The value is not valid."], problem.Errors[field]);
    }

    [Fact]
    public async Task Invalid_value_object_names_its_field_in_development()
    {
        await using var app = await StartAsync("Development");

        using var response = await PutAsync(app, """{"seats":4,"correction":"Closest","name":" "}""");

        var problem = await response.AssertValidationProblemAsync("name");
        Assert.Equal(["The account name is required."], problem.Errors["name"]);
    }

    [Fact]
    public async Task Development_still_adds_the_exception_for_the_developer()
    {
        await using var app = await StartAsync("Development");

        using var response = await PutAsync(app, """{"seats":"many","correction":"Closest"}""");

        var problem = await response.AssertValidationProblemAsync("$.seats");
        var exception = Assert.IsType<JsonElement>(problem.Extensions["exception"]);
        Assert.Contains("$.seats", exception.GetProperty("message").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Development_answers_the_same_as_production()
    {
        const string json = """{"seats":"many","correction":"Closest"}""";
        await using var development = await StartAsync("Development");
        await using var production = await StartAsync("Production");

        using var actual = await PutAsync(development, json);
        using var expected = await PutAsync(production, json);

        Assert.Equal(await MembersAsync(expected), await MembersAsync(actual));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    public async Task Body_without_a_readable_field_answers_the_same_in_both_environments(string json)
    {
        await using var development = await StartAsync("Development");
        await using var production = await StartAsync("Production");

        using var actual = await PutAsync(development, json);
        using var expected = await PutAsync(production, json);

        Assert.Equal(await MembersAsync(expected), await MembersAsync(actual));
    }

    [Fact]
    public async Task Json_that_the_app_itself_cannot_read_stays_a_500()
    {
        await using var app = await StartAsync("Development");
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(
            new Uri("/broken", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertProblemAsync(HttpStatusCode.InternalServerError);
        Assert.DoesNotContain(
            await MembersAsync(response),
            member => member.StartsWith("\"errors\"", StringComparison.Ordinal));
    }

    private static Task<WebApplication> StartAsync(string environment) =>
        BankingApi.StartAsync(
            app =>
            {
                app.MapPut("/seats", (SeatsRequest request) => TypedResults.Ok(request));
                app.MapGet("/broken", IResult () => throw new JsonException("Stored value"));
            },
            environment);

    private static async Task<string[]> MembersAsync(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return
        [
            .. body.RootElement.EnumerateObject()
                .Where(member => member.Name is not ("traceId" or "exception"))
                .Select(member => member.ToString()),
        ];
    }

    private static async Task<HttpResponseMessage> PutAsync(WebApplication app, string json)
    {
        using var client = app.GetTestClient();
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        return await client.PutAsync(
            new Uri("/seats", UriKind.Relative),
            content,
            TestContext.Current.CancellationToken);
    }
}

[JsonConverter(typeof(JsonStringEnumConverter<SeatCorrection>))]
public enum SeatCorrection
{
    None = 0,
    Closest = 1,
}

public sealed record SeatsRequest(int Seats, SeatCorrection Correction, AccountName? Name = null);
