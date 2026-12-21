using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<Moderato.Analyzers.Api.EndpointHandlerAnalyzer>;

namespace Moderato.Analyzers.Tests.Api;

/// <summary>
/// MOD0801: the handler of a <c>Map*</c> call in an <c>IEndpoint</c> is an inline lambda. MOD0802: each of its
/// parameters names its binding source; special types (<c>CancellationToken</c>, <c>HttpContext</c>, a type with
/// <c>BindAsync</c>) are exempt.
/// </summary>
public sealed class MappingAnEndpoint
{
    // The ASP.NET Core and Moderato shapes the rules recognise.
    private const string Shapes = """

        namespace Microsoft.AspNetCore.Routing
        {
            public interface IEndpointRouteBuilder;
        }

        namespace Microsoft.AspNetCore.Builder
        {
            public sealed class RouteHandlerBuilder
            {
                public RouteHandlerBuilder WithName(string name) => this;
            }

            public static class EndpointRouteBuilderExtensions
            {
                public static RouteHandlerBuilder MapGet(this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder app, string pattern, Delegate handler) => new();
                public static RouteHandlerBuilder MapPost(this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder app, string pattern, Delegate handler) => new();
            }
        }

        namespace Microsoft.AspNetCore.Mvc
        {
            [AttributeUsage(AttributeTargets.Parameter)] public sealed class FromRouteAttribute : Attribute;
            [AttributeUsage(AttributeTargets.Parameter)] public sealed class FromBodyAttribute : Attribute;
            [AttributeUsage(AttributeTargets.Parameter)] public sealed class FromQueryAttribute : Attribute;
            [AttributeUsage(AttributeTargets.Parameter)] public sealed class FromServicesAttribute : Attribute;
            [AttributeUsage(AttributeTargets.Parameter)] public sealed class FromHeaderAttribute : Attribute;
        }

        namespace Microsoft.AspNetCore.Http
        {
            [AttributeUsage(AttributeTargets.Parameter)] public sealed class AsParametersAttribute : Attribute;
            public abstract class HttpContext;
        }

        namespace Moderato.AspNetCore.Endpoints
        {
            public interface IEndpoint
            {
                static abstract void Map(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder app);
            }
        }

        public sealed record OpenAccountRequest(string Name);
        public sealed record AccountsQuery(int Page);
        public sealed class OpenAccountHandler;

        public readonly record struct IfMatchVersion(long Version)
        {
            public static ValueTask<IfMatchVersion?> BindAsync(Microsoft.AspNetCore.Http.HttpContext context, System.Reflection.ParameterInfo parameter) => default;
        }
        """;

    private const string Usings = """
        using Microsoft.AspNetCore.Builder;
        using Microsoft.AspNetCore.Http;
        using Microsoft.AspNetCore.Mvc;
        using Microsoft.AspNetCore.Routing;
        using Moderato.AspNetCore.Endpoints;

        """;

    [Fact]
    public Task Inline_lambda_with_a_binding_source_on_every_parameter_is_not_reported() =>
        Verify.VerifyAsync(Usings + """
        public sealed class OpenAccountEndpoint : IEndpoint
        {
            public static void Map(IEndpointRouteBuilder app) =>
                app.MapPost("/customers/{customerId}/accounts", (
                    [FromRoute] long customerId, [FromBody] OpenAccountRequest request, [FromQuery] string? note,
                    [FromHeader] string? tenant, [AsParameters] AccountsQuery query, [FromServices] OpenAccountHandler handler,
                    IfMatchVersion expected, HttpContext context, CancellationToken cancellationToken) => 1)
                   .WithName("OpenAccount");
        }
        """ + Shapes, "Banking.Api");

    [Fact]
    public Task Parameter_without_a_binding_source_is_reported() => Verify.VerifyAsync(Usings + """
        public sealed class OpenAccountEndpoint : IEndpoint
        {
            public static void Map(IEndpointRouteBuilder app) =>
                app.MapPost("/customers/{customerId}/accounts", (
                    long {|MOD0802:customerId|}, [FromBody] OpenAccountRequest request, OpenAccountHandler {|MOD0802:handler|}) => 1);
        }
        """ + Shapes, "Banking.Api");

    [Fact]
    public Task Method_group_handler_is_reported() => Verify.VerifyAsync(Usings + """
        public sealed class OpenAccountEndpoint : IEndpoint
        {
            public static void Map(IEndpointRouteBuilder app) =>
                app.MapPost("/customers/{customerId}/accounts", {|MOD0801:HandleAsync|});

            private static int HandleAsync([FromRoute] long customerId) => 1;
        }
        """ + Shapes, "Banking.Api");

    [Fact]
    public Task Map_outside_an_endpoint_is_not_checked() => Verify.VerifyAsync(Usings + """
        public static class HealthEndpoints
        {
            public static void Map(IEndpointRouteBuilder app) =>
                app.MapGet("/health", Handle);

            private static int Handle(long id) => 1;
        }
        """ + Shapes, "Banking.Api");

    [Fact]
    public Task Test_projects_are_not_checked() => Verify.VerifyAsync(Usings + """
        public sealed class OpenAccountEndpoint : IEndpoint
        {
            public static void Map(IEndpointRouteBuilder app) =>
                app.MapPost("/customers/{customerId}/accounts", Handle);

            private static int Handle(long customerId) => 1;
        }
        """ + Shapes, "Banking.Api.Tests");
}
