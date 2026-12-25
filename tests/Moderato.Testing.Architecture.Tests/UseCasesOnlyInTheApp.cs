using System.Reflection;
using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class UseCasesOnlyInTheApp : IDisposable
{
    // Stand-ins with the real full names: the rule matches by name.
    private const string Framework = """
        using System;
        namespace Moderato.Authorization { public sealed class OnlyInAppAttribute : Attribute { } }
        namespace ModelContextProtocol.Server
        {
            public sealed class McpServerToolAttribute : Attribute { }
            public sealed class McpServerResourceAttribute : Attribute { }
        }
        namespace Moderato.AspNetCore.Endpoints
        {
            public static class AcceptAccessTokenEndpointConventionBuilderExtensions
            {
                public static T AcceptAccessToken<T>(this T builder) => builder;
            }
        }
        """;

    private const string Application = """
        namespace Shop.Application
        {
            [Moderato.Authorization.OnlyInApp] public sealed class RefundHandler { public string Handle() => "refunded"; }
            public sealed class FindHandler { public string Handle() => "found"; }
        }
        """;

    private const string Usings = """
        using System;
        using ModelContextProtocol.Server;
        using Moderato.AspNetCore.Endpoints;
        using Shop.Application;

        """;

    private readonly Sample _sample = new();

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void A_tool_that_sends_the_user_to_the_app_conforms() => ModuleConventions.For(module => module.Api(Api("""
        public sealed class PaymentTools(FindHandler find)
        {
            [McpServerTool] public string FindPayment() => find.Handle();
            [McpServerTool] public string RefundPayment() => "https://app.example.com/payments/7";
        }
        public sealed class RefundEndpoint { public static Func<RefundHandler, string> Map() => handler => handler.Handle(); }
        public sealed class FindEndpoint { public static object Map() => new Func<FindHandler, string>(handler => handler.Handle()).AcceptAccessToken(); }
        """))).OnlyInAppUseCasesStayInTheApp();

    [Theory]
    [InlineData("""
        public sealed class PaymentTools(RefundHandler refund)
        {
            [McpServerTool] public string Refund() => refund.Handle();
        }
        """)]
    [InlineData("""
        public sealed class PaymentTools
        {
            [McpServerTool] public static string Refund(RefundHandler refund) => refund.Handle();
        }
        """)]
    [InlineData("""
        public sealed class PaymentTools
        {
            [McpServerResource] public static string Refund(IServiceProvider services) => ((RefundHandler)services.GetService(typeof(RefundHandler))!).Handle();
        }
        """)]
    [InlineData("""
        public sealed class PaymentTools(Helper helper) { [McpServerTool] public string Refund() => helper.Refund(); }
        public sealed class Helper(RefundHandler refund) { public string Refund() => refund.Handle(); }
        """)]
    [InlineData("""
        public sealed class PaymentTools
        {
            public static object Map() => new Func<RefundHandler, string>(handler => handler.Handle()).AcceptAccessToken();
        }
        """)]
    public void A_tool_or_an_endpoint_for_access_tokens_that_uses_it_is_listed(string source)
    {
        var api = Api(source);

        var message = Violations.Of(
            () => ModuleConventions.For(module => module.Api(api)).OnlyInAppUseCasesStayInTheApp());

        Assert.Contains("PaymentTools uses RefundHandler", message, StringComparison.Ordinal);
    }

    private Assembly Api(string source)
    {
        _sample.Add("Framework", Framework);
        _sample.Add("Shop.Application", Application);
        return _sample.Add("Shop.Api", Usings + source);
    }
}
