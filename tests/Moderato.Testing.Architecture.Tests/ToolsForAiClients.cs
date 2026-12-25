using System.Reflection;
using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class ToolsForAiClients : IDisposable
{
    // Stand-ins with the real full names: the rule matches by name.
    private const string Framework = """
        using System;
        namespace Microsoft.AspNetCore.Authorization
        {
            public interface IAuthorizeData { string? Policy { get; set; } }
            public interface IAllowAnonymous { }
            public sealed class AuthorizeAttribute : Attribute, IAuthorizeData
            {
                public AuthorizeAttribute() { }
                public AuthorizeAttribute(string policy) => Policy = policy;
                public string? Policy { get; set; }
            }
            public sealed class AllowAnonymousAttribute : Attribute, IAllowAnonymous { }
        }
        namespace ModelContextProtocol.Server { public sealed class McpServerToolAttribute : Attribute { } }
        namespace Moderato.AspNetCore.Mcp { public sealed class InAppAction { } }
        """;

    private const string Domain = """
        namespace Shop.Domain
        {
            public sealed class Order { public bool Send() => true; }
        }
        """;

    private const string Application = """
        using System.Threading.Tasks;
        using Moderato.Contracts;
        namespace Shop.Application
        {
            public sealed record FindOrdersQuery : PageRequest;
            public sealed class FindOrdersHandler
            {
                public Task<PagedResult<string>> HandleAsync(FindOrdersQuery query) =>
                    Task.FromResult(PagedResult.Create<string>([], 1, 10, 0));
            }
            public sealed class SendOrderHandler { public Task<string> HandleAsync() => Task.FromResult("sent"); }
            public interface IOrderReadStore { string Get(); }
        }
        """;

    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.Threading.Tasks;
        using Microsoft.AspNetCore.Authorization;
        using ModelContextProtocol.Server;
        using Moderato.AspNetCore.Mcp;
        using Moderato.Contracts;
        using Shop.Application;
        using Shop.Domain;

        """;

    private readonly Sample _sample = new();

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void A_tool_with_a_permission_one_use_case_and_a_page_conforms() => Shop("""
        public sealed class OrderTools(FindOrdersHandler find, SendOrderHandler send)
        {
            [McpServerTool, Authorize(Policy = "shop.read")]
            public Task<PagedResult<string>> FindOrders(FindOrdersQuery query) => find.HandleAsync(query);

            [McpServerTool, Authorize("shop.send")]
            public async Task<string> SendOrder()
            {
                await Task.Yield();
                return await Task.Run(() => SendAsync());
            }

            private Task<string> SendAsync() => send.HandleAsync();
        }
        [Authorize(Policy = "shop.refund")]
        public sealed class RefundTools
        {
            [McpServerTool] public Task<InAppAction> RefundOrder() => Task.FromResult(new InAppAction());
        }
        """).ToolsAreThinAdapters();

    [Theory]
    [InlineData(
        "[McpServerTool] public Task<string> Send(SendOrderHandler send) => send.HandleAsync();",
        "names no permission")]
    [InlineData(
        "[McpServerTool, Authorize] public Task<string> Send(SendOrderHandler send) => send.HandleAsync();",
        "names no permission")]
    [InlineData(
        """[McpServerTool, Authorize("shop.send")] public string Send() => "sent";""",
        "calls no use case")]
    [InlineData(
        """
        [McpServerTool, Authorize("shop.send")]
        public async Task<string> Send(SendOrderHandler send, FindOrdersHandler find)
        {
            await find.HandleAsync(new FindOrdersQuery());
            return await send.HandleAsync();
        }
        """,
        "calls 2 use cases: FindOrdersHandler, SendOrderHandler")]
    [InlineData(
        """
        [McpServerTool, Authorize("shop.send")]
        public async Task<string> Send(SendOrderHandler send, IOrderReadStore store) =>
            store.Get() + await send.HandleAsync();
        """,
        "goes past the use case to IOrderReadStore")]
    [InlineData(
        """
        [McpServerTool, Authorize("shop.send")]
        public async Task<string> Send(SendOrderHandler send) =>
            new Order().Send() ? await send.HandleAsync() : "";
        """,
        "goes past the use case to Order")]
    [InlineData(
        """
        [McpServerTool, Authorize("shop.read")]
        public async Task<IReadOnlyList<string>> Send(FindOrdersHandler find) =>
            (await find.HandleAsync(new FindOrdersQuery())).Items;
        """,
        "answers a whole list, not PagedResult<T>")]
    [InlineData(
        """
        [McpServerTool, Authorize("shop.read")]
        public Task<PagedResult<string>> Send(FindOrdersHandler find) => find.HandleAsync(new FindOrdersQuery());
        """,
        "answers a page the client cannot choose")]
    public void A_tool_that_does_more_or_says_less_is_listed(string tool, string problem)
    {
        var module = Shop($"public sealed class OrderTools {{ {tool} }}");

        var message = Violations.Of(() => module.ToolsAreThinAdapters());

        Assert.Contains($"OrderTools.Send {problem}", message, StringComparison.Ordinal);
        Assert.Contains("1 violation(s)", message, StringComparison.Ordinal);
    }

    private ModuleConventions Shop(string source)
    {
        _sample.Add("Framework", Framework);
        var domain = _sample.Add("Shop.Domain", Domain);
        var application = _sample.Add("Shop.Application", Application);
        Assembly api = _sample.Add("Shop.Api", Usings + source);
        return ModuleConventions.For(module => module.Domain(domain).Application(application).Api(api));
    }
}
