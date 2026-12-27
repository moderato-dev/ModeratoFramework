using System.Reflection;
using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class HandlersAndTheirContract : IDisposable
{
    private const string Conforming = """
        public sealed record GetAccountQuery(string Id) : IQuery<string>;
        public sealed class GetAccountHandler : IQueryHandler<GetAccountQuery, string>
        {
            public Task<string> HandleAsync(GetAccountQuery query, CancellationToken cancellationToken) => Task.FromResult(query.Id);
            private Task Internal() => Task.CompletedTask;
        }
        public sealed record CloseAccountCommand(string Id);
        public sealed class CloseAccountHandler : ICommandHandler<CloseAccountCommand, int>
        {
            public Task<int> HandleAsync(CloseAccountCommand command, CancellationToken cancellationToken) => Task.FromResult(1);
        }
        public sealed class Helper { public Task Run() => Task.CompletedTask; }
        """;

    private readonly Sample _sample = new();

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void Handlers_of_queries_and_commands_conform_and_other_classes_are_free() =>
        Check(Application(Conforming));

    [Fact]
    public void A_handler_without_the_contract_is_listed()
    {
        var application = Application(Conforming + """
            public sealed class ReopenAccountHandler { public Task HandleAsync(string id, CancellationToken cancellationToken) => Task.CompletedTask; }
            """);

        var message = Violations.Of(() => Check(application));

        Assert.Contains("ReopenAccountHandler implements neither", message, StringComparison.Ordinal);
        Assert.DoesNotContain("GetAccountHandler", message, StringComparison.Ordinal);
        Assert.DoesNotContain("CloseAccountHandler", message, StringComparison.Ordinal);
        Assert.DoesNotContain("Helper", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_public_method_beside_the_contract_is_listed()
    {
        var application = Application("""
            public sealed class RenameAccountHandler : ICommandHandler<string, int>
            {
                public Task<int> HandleAsync(string command, CancellationToken cancellationToken) => Task.FromResult(1);
                public Task<string> GetNameAsync(CancellationToken cancellationToken) => Task.FromResult("name");
            }
            """);

        var message = Violations.Of(() => Check(application));

        Assert.Contains("RenameAccountHandler.GetNameAsync is beside the contract", message, StringComparison.Ordinal);
        Assert.DoesNotContain("RenameAccountHandler.HandleAsync", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_handler_named_as_an_exception_is_skipped()
    {
        var application = Application(
            "public sealed class ImportHandler { public Task RunAsync() => Task.CompletedTask; }");
        var import = application.GetTypes().Single(type => type.Name == "ImportHandler");

        ModuleConventions.For(module => module.Application(application)).HandlersImplementTheContract(import);
    }

    [Fact]
    public void An_authorization_handler_is_no_use_case_handler()
    {
        _sample.Add("Microsoft.AspNetCore.Authorization", """
            namespace Microsoft.AspNetCore.Authorization
            {
                public interface IAuthorizationHandler { }
                public abstract class AuthorizationHandler<TRequirement, TResource> : IAuthorizationHandler { }
            }
            """);

        Check(Application("""
            public sealed class AccountAuthorizationHandler : Microsoft.AspNetCore.Authorization.AuthorizationHandler<string, string>
            {
                public static bool CanReadEveryAccount(string user) => user.Length > 0;
            }
            """));
    }

    [Fact]
    public void A_rule_without_the_assemblies_it_needs_is_a_configuration_error() =>
        Assert.Throws<InvalidOperationException>(() => ModuleConventions.For(_ => { }).HandlersImplementTheContract());

    private static void Check(Assembly application) =>
        ModuleConventions.For(module => module.Application(application)).HandlersImplementTheContract();

    private Assembly Application(string code) => _sample.Add("Banking.Application", $$"""
        using System.Threading;
        using System.Threading.Tasks;
        using Moderato.Contracts;
        namespace Banking.Application.Accounts
        {
            {{code}}
        }
        """);
}
