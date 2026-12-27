using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<Moderato.Analyzers.Api.WriteEndpointAnalyzer>;

namespace Moderato.Analyzers.Tests.Api;

/// <summary>
/// MOD0804: a <c>MapPost</c> that answers 201 has <c>.RequireIdempotencyKey()</c>.
/// </summary>
public sealed class WritingThroughAnEndpoint
{
    private const string Idempotency = """

        namespace Moderato.Idempotency.AspNetCore
        {
            public sealed class IdempotencyKeyMetadata;

            public static class IdempotencyExtensions
            {
                public static Builder RequireIdempotencyKey(this Builder builder) => builder;
            }
        }
        """;

    private const string Shapes = """

        public interface IApp;

        public sealed class Builder
        {
            public Builder WithName(string name) => this;
            public Builder Produces(int status) => this;
        }

        public static class Routes
        {
            public static Builder MapGet(this IApp app, string pattern, Delegate handler) => new();
            public static Builder MapPost(this IApp app, string pattern, Delegate handler) => new();
            public static Builder MapPut(this IApp app, string pattern, Delegate handler) => new();
            public static Builder MapPatch(this IApp app, string pattern, Delegate handler) => new();
            public static Builder MapDelete(this IApp app, string pattern, Delegate handler) => new();
        }

        public static class StatusCodes { public const int Status201Created = 201; }

        public static class Answers
        {
            public static string ToCreated(this string id) => id;
            public static string ToOk(this string id) => id;
        }

        namespace Moderato.AspNetCore.Endpoints
        {
            public interface IEndpoint;
        }
        """;

    private const string Usings = """
        using Moderato.AspNetCore.Endpoints;
        using Moderato.Idempotency.AspNetCore;

        """;

    private static Task VerifyMapAsync(string statements) => Verify.VerifyAsync(
        Usings + $$"""
        public sealed class AccountEndpoint : IEndpoint
        {
            public static void Map(IApp app)
            {
                {{statements}}
            }
        }
        """ + Shapes + Idempotency,
        "Banking.Api");

    [Theory]
    [InlineData("""app.{|MOD0804:MapPost|}("/accounts", () => "1".ToCreated());""")]
    [InlineData(
        """app.{|MOD0804:MapPost|}("/accounts", () => "1")"""
        + ".Produces(StatusCodes.Status201Created);")]
    public Task A_create_without_an_idempotency_key_is_reported(string map) => VerifyMapAsync(map);

    [Fact]
    public Task A_create_with_a_key_and_a_write_that_creates_nothing_are_not_reported() => VerifyMapAsync("""
        app.MapPost("/accounts", () => "1".ToCreated()).RequireIdempotencyKey();
        app.MapPut("/accounts/1", () => "1".ToCreated());
        app.MapPost("/accounts/1/close", () => "1".ToOk());
        """);

    [Fact]
    public Task Configuration_through_a_variable_counts() => VerifyMapAsync("""
        var open = app.MapPost("/accounts", () => "1".ToCreated()).WithName("Open");
        open.WithName("OpenAccount").RequireIdempotencyKey();
        """);

    [Fact]
    public Task Without_the_packages_nothing_is_reported() => Verify.VerifyAsync(
        """
        using Moderato.AspNetCore.Endpoints;

        public sealed class AccountEndpoint : IEndpoint
        {
            public static void Map(IApp app) => app.MapPost("/accounts", () => "1".ToCreated());
        }
        """ + Shapes,
        "Banking.Api");

    [Fact]
    public Task Outside_an_endpoint_nothing_is_reported() => Verify.VerifyAsync(
        """
        public static class Program
        {
            public static void Map(IApp app) => app.MapPost("/accounts", () => "1".ToCreated());
        }
        """ + Shapes + Idempotency,
        "Banking.Host");
}
