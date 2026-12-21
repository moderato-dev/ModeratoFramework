using Moderato.Analyzers.Tests.Results;
using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<
    Moderato.Analyzers.DataAccess.QueryableExposureAnalyzer>;

namespace Moderato.Analyzers.Tests.DataAccess;

public sealed class ExposingIQueryable
{
    private const string Model = """
        public sealed record Customer(long Id);
        public sealed class CustomerSet : IQueryable<Customer>
        {
            public Type ElementType => typeof(Customer);
            public System.Linq.Expressions.Expression Expression => throw new NotSupportedException();
            public IQueryProvider Provider => throw new NotSupportedException();
            public IEnumerator<Customer> GetEnumerator() => throw new NotSupportedException();
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }
        """;

    [Fact]
    public Task From_a_repository_is_reported() => Verify.VerifyAsync(Model + """
        public interface ICustomerRepository
        {
            IQueryable<Customer> {|MOD0401:Query|}();
            Task<IQueryable<Customer>> {|MOD0401:QueryAsync|}(CancellationToken cancellationToken);
            Task<List<Customer>> {|MOD0401:FindAsync|}(Func<IQueryable<Customer>, IQueryable<Customer>> filter);
            IQueryable {|MOD0401:Untyped|} { get; }
        }

        public sealed class OrderRepository
        {
            public CustomerSet {|MOD0401:Customers|} => new();
            internal IOrderedQueryable<Customer> {|MOD0401:Sorted|}() => throw new NotSupportedException();
        }
        """);

    [Fact]
    public Task From_a_port_in_a_domain_project_is_reported() => Verify.VerifyAsync(Model + """
        public interface IEligibleCustomers
        {
            IQueryable<Customer> {|MOD0401:All|}();
        }

        public sealed class NotAPort
        {
            public IQueryable<Customer> All() => new CustomerSet();
        }
        """, "Banking.Domain");

    [Fact]
    public Task From_a_public_contract_is_reported() => Verify.VerifyAsync(Model + """
        public sealed record CustomerPage(IQueryable<Customer> Items)
        {
            public IQueryable<Customer> {|MOD0401:Rest|} { get; init; } = Items;
        }

        internal sealed class Internal
        {
            public IQueryable<Customer>? Hidden { get; init; }
        }
        """.Replace("IQueryable<Customer> Items)", "IQueryable<Customer> {|MOD0401:Items|})", StringComparison.Ordinal),
        "Banking.Application.Contracts");

    [Fact]
    public Task Inside_a_repository_implementation_is_not_reported() => Verify.VerifyAsync(Model + """
        public interface ICustomerRepository
        {
            Task<IReadOnlyList<Customer>> ListAsync(CancellationToken cancellationToken);
        }

        internal sealed class CustomerRepository(CustomerSet customers) : ICustomerRepository
        {
            public Task<IReadOnlyList<Customer>> ListAsync(CancellationToken cancellationToken) =>
                Task.FromResult<IReadOnlyList<Customer>>([.. Active().Where(c => c.Id > 0)]);

            private IQueryable<Customer> Active() => customers;
        }

        public sealed class CustomerQueries
        {
            public IQueryable<Customer> NotARepository() => new CustomerSet();
        }
        """, "Banking.Infrastructure.Database");

    [Fact]
    public Task Is_not_reported_in_the_documented_Banking_sample() =>
        Verify.VerifyAsync(BankingSample.All, "Banking.Domain");
}
