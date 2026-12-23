using Moderato.Analyzers.Tests.Infrastructure;
using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<
    Moderato.Analyzers.Architecture.MappingLocationAnalyzer>;

namespace Moderato.Analyzers.Tests.Architecture;

public sealed class MappingToAContract
{
    private const string Contracts = """
        namespace Moderato.Contracts
        {
            public interface IIntegrationEvent;
        }

        namespace Banking.Contracts
        {
            public sealed record AccountResponse { public long Id { get; init; } public string? Name { get; init; } public int Lines { get; init; } }
            public sealed record AccountItem(long Id, string? Name, int Lines);
            public sealed record AccountOpened(long Id, string? Name, int Lines) : Moderato.Contracts.IIntegrationEvent;
            public sealed record AccountsListed(System.Collections.Generic.IReadOnlyList<AccountItem> Accounts) : Moderato.Contracts.IIntegrationEvent;
        }
        """;

    private const string Domain = """
        using System.Collections.Generic;

        namespace Banking.Domain
        {
            public sealed class Account { public long Id { get; init; } public string? Name { get; init; } public int Balance { get; init; } public List<int> Lines { get; } = []; }
        }
        """;

    private const string Usings = """
        using System.Linq.Expressions;
        using Banking.Contracts;
        using Banking.Domain;

        """;

    [Fact]
    public Task A_response_built_in_a_handler_is_reported() => VerifyAsync("Banking.Application", """
        public sealed class GetAccountHandler
        {
            public AccountResponse Get(Account account) =>
                {|MOD0506:new AccountResponse { Id = account.Id, Name = account.Name, Lines = 1 }|};

            public AccountItem Item(Account account) => {|MOD0506:new(account.Id, account.Name, 1)|};
        }
        """);

    [Fact]
    public Task An_id_response_and_an_integration_event_may_be_built_in_the_handler() =>
        VerifyAsync("Banking.Application", """
            public sealed class OpenAccountHandler
            {
                public AccountResponse Open(Account account) => new() { Id = account.Id, Name = account.Name };

                public AccountOpened Announce(Account account) => new(account.Id, account.Name, 1);
            }
            """);

    [Fact]
    public Task The_parts_of_an_integration_event_are_built_with_it() => VerifyAsync("Banking.Application", """
        public sealed class PublishAccounts
        {
            public AccountsListed Announce(List<Account> accounts) =>
                new([.. accounts.Select(account => new AccountItem(account.Id, account.Name, 1))]);
        }
        """);

    [Theory]
    [InlineData("Banking.Application")]
    [InlineData("Banking.Api")]
    public Task A_mapping_method_outside_the_mappings_class_is_reported(string assemblyName) =>
        VerifyAsync(assemblyName, """
            public static class AccountExtensions
            {
                public static AccountResponse {|MOD0506:ToResponse|}(this Account account) => new() { Id = account.Id };

                public static IReadOnlyList<AccountResponse> {|MOD0506:ToResponses|}(this IEnumerable<Account> accounts) => [];

                public static int CountLines(this Account account) => account.Lines.Count;
            }
            """);

    [Fact]
    public Task The_mappings_class_of_the_aggregate_maps() => VerifyAsync("Banking.Application", """
        public static class AccountMappings
        {
            public static readonly Expression<Func<Account, AccountItem>> ToListItem = a => new AccountItem(a.Id, a.Name, 1);

            public static AccountResponse ToResponse(this Account account) =>
                new() { Id = account.Id, Name = account.Name, Lines = account.Lines.Count };
        }
        """);

    [Fact]
    public Task A_mappings_class_outside_the_application_is_reported() => VerifyAsync("Banking.Api", """
        public static class AccountMappings
        {
            public static AccountResponse {|MOD0506:ToResponse|}(this Account account) => new() { Id = account.Id };
        }
        """);

    [Fact]
    public Task A_plain_projection_of_an_aggregate_in_a_read_store_is_reported() =>
        VerifyAsync("Banking.Infrastructure.Database", """
            public sealed class AccountReadStore(IQueryable<Account> accounts)
            {
                public IQueryable<AccountResponse> Find() =>
                    accounts.Select(a => {|MOD0506:new AccountResponse { Id = a.Id, Name = a.Name }|});
            }
            """);

    [Fact]
    public Task A_computed_row_may_be_projected_in_the_read_store() =>
        VerifyAsync("Banking.Infrastructure.Database", """
            public sealed class AccountReadStore(IQueryable<Account> accounts)
            {
                public IQueryable<AccountResponse> Counted() =>
                    accounts.Select(a => new AccountResponse { Id = a.Id, Name = a.Name, Lines = a.Lines.Count });

                public IQueryable<AccountResponse> Looked() =>
                    accounts.Select(a => new AccountResponse { Id = a.Id, Lines = accounts.Count(b => b.Name == a.Name) });

                public IQueryable<AccountResponse> Rows() =>
                    accounts.Select(a => new { a.Id, a.Name }).Select(r => new AccountResponse { Id = r.Id, Name = r.Name });
            }
            """);

    [Fact]
    public Task Tests_build_any_contract() => VerifyAsync("Banking.IntegrationTests", """
        public static class Expected
        {
            public static AccountResponse Response(this Account account) => new() { Id = 1, Name = account.Name, Lines = 1 };
        }
        """);

    private static async Task VerifyAsync(string assemblyName, string source)
    {
        var spec = await Verify.CreateAsync(Usings + source, assemblyName);
        spec.TestState.AdditionalReferences.Add(
            await Assemblies.CompileAsync("Banking.Application.Contracts", Contracts));
        spec.TestState.AdditionalReferences.Add(await Assemblies.CompileAsync("Banking.Domain", Domain));
        await spec.RunAsync(TestContext.Current.CancellationToken);
    }
}
