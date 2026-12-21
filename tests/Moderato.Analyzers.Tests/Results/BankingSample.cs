namespace Moderato.Analyzers.Tests.Results;

/// <summary>
/// The Banking "open account" sample from the dotnet-backend skill (example-domain.md, example-application-api.md,
/// example-infrastructure.md) in compilable form, with ASP.NET Core and EF Core replaced by minimal stand-ins.
/// No Moderato rule may fire on it.
/// </summary>
internal static class BankingSample
{
    public const string Domain = """
        using System.Text.RegularExpressions;

        public static class AccountConstants
        {
            public const int MaxAccountsPerCustomer = 5;
            public const int NameMaxLength = 100;
            public const string NamePattern = @"^[\p{L}\p{N} .'-]+$";
        }

        public readonly record struct CustomerId(long Value);

        public readonly record struct AccountId(Guid Value)
        {
            public static AccountId New(TimeProvider time) => new(Guid.CreateVersion7(time.GetUtcNow()));
        }

        public sealed record InvalidAccountNameError(string Reason) : InvalidError("accounts.name-invalid");
        public sealed record MaxAccountsReachedError(int Actual, int Maximum) : RuleViolationError("accounts.max-reached");
        public sealed record CustomerBlockedError(CustomerId CustomerId) : RuleViolationError("accounts.customer-blocked");
        public sealed record CustomerNotFoundError(CustomerId CustomerId) : NotFoundError("customers.not-found");

        public union OpenAccountRuleError(MaxAccountsReachedError, CustomerBlockedError);
        public union OpenAccountError(InvalidAccountNameError, CustomerNotFoundError,
            MaxAccountsReachedError, CustomerBlockedError, ConcurrencyConflictError)
        {
            public static implicit operator OpenAccountError(OpenAccountRuleError error) => error switch
            {
                MaxAccountsReachedError e => e,
                CustomerBlockedError e => e,
            };
        }

        public sealed record AccountName
        {
            public string Value { get; }
            private AccountName(string value) => Value = value;

            public static Result<AccountName, InvalidAccountNameError> Create(string? value)
            {
                if (string.IsNullOrWhiteSpace(value))
                    return new InvalidAccountNameError("empty");

                if (value.Length > AccountConstants.NameMaxLength)
                    return new InvalidAccountNameError("tooLong");

                if (!NameRegex().IsMatch(value))
                    return new InvalidAccountNameError("invalidCharacters");

                return new AccountName(value.Trim());
            }

            // [GeneratedRegex] in the sample; the regex generator does not run in these tests.
            private static Regex NameRegex() => new(AccountConstants.NamePattern);
        }

        public sealed record Account(AccountId Id, AccountName Name, DateTimeOffset OpenedAt);

        public sealed record AccountOpened(CustomerId CustomerId, AccountId AccountId, AccountName Name);

        public abstract class AggregateRoot(
            long version
        )
        {
            private readonly List<object> _events = [];
            public long Version { get; } = version;
            public IReadOnlyList<object> Events => _events;
            protected void Raise(object domainEvent) => _events.Add(domainEvent);
            public IReadOnlyList<object> DequeueEvents() => [.. _events];
        }

        public sealed class CustomerAccounts(
            CustomerId customerId,
            bool isBlocked,
            IEnumerable<Account> accounts,
            long version
        ) : AggregateRoot(version)
        {
            private readonly List<Account> _accounts = [.. accounts];

            public CustomerId CustomerId { get; } = customerId;
            public bool IsBlocked { get; private set; } = isBlocked;
            public IReadOnlyList<Account> Accounts => _accounts;
            public bool CanOpenAccount => !IsBlocked && _accounts.Count < AccountConstants.MaxAccountsPerCustomer;

            public Result<Account, OpenAccountRuleError> OpenAccount(AccountName name, TimeProvider time)
            {
                if (IsBlocked)
                    return (OpenAccountRuleError)new CustomerBlockedError(CustomerId);

                if (_accounts.Count >= AccountConstants.MaxAccountsPerCustomer)
                    return (OpenAccountRuleError)new MaxAccountsReachedError(
                        _accounts.Count + 1,
                        AccountConstants.MaxAccountsPerCustomer);

                var account = new Account(AccountId.New(time), name, time.GetUtcNow());
                _accounts.Add(account);
                Raise(new AccountOpened(CustomerId, account.Id, name));
                return account;
            }
        }

        public interface ICustomerAccountsRepository
        {
            Task<CustomerAccounts?> GetAsync(CustomerId customerId, CancellationToken cancellationToken);
            Task<Result<ConcurrencyConflictError>> SaveAsync(CustomerAccounts customer, CancellationToken cancellationToken);
        }
        """;

    public const string Application = """
        public sealed record OpenAccountRequest
        {
            public required string Name { get; init; }
        }

        public sealed record OpenAccountResponse
        {
            public required Guid AccountId { get; init; }
        }

        public sealed class OpenAccountHandler(
            ICustomerAccountsRepository repository,
            TimeProvider time
        )
        {
            public async Task<Result<OpenAccountResponse, OpenAccountError>> HandleAsync(
                CustomerId customerId, OpenAccountRequest request, CancellationToken cancellationToken)
            {
                var name = AccountName.Create(request.Name);
                if (name.IsFailure)
                    return (OpenAccountError)name.Error;

                var customer = await repository.GetAsync(customerId, cancellationToken);
                if (customer is null)
                    return (OpenAccountError)new CustomerNotFoundError(customerId);

                var opened = customer.OpenAccount(name.Value, time);
                if (opened.IsFailure)
                    return (OpenAccountError)opened.Error;

                var saved = await repository.SaveAsync(customer, cancellationToken);
                if (saved.IsFailure)
                    return (OpenAccountError)saved.Error;

                return new OpenAccountResponse { AccountId = opened.Value.Id.Value };
            }
        }

        public sealed class OpenAccountRuleHandler
        {
            // The handler variant of example-application-api.md: the rule error mapped inline.
            public Result<Account, OpenAccountError> Open(CustomerAccounts customer, AccountName name, TimeProvider time)
            {
                var opened = customer.OpenAccount(name, time);
                if (opened.IsFailure)
                    return opened.Error switch
                    {
                        MaxAccountsReachedError e => (OpenAccountError)e,
                        CustomerBlockedError e => (OpenAccountError)e,
                    };

                return opened.Value;
            }
        }
        """;

    public const string Api = """
        public interface IResult;
        public sealed record HttpResult(int Status, object? Body) : IResult;

        namespace Moderato.AspNetCore.ProblemDetails
        {
            public interface IProblemFactory
            {
                IResult From<TError>(TError error) where TError : notnull;
                IResult Validation<TError>(TError error, string field) where TError : notnull;
                IResult Create<TError>(TError error, int status) where TError : notnull;
            }
        }

        public static class Results
        {
            public static IResult Created(string location, object body) => new HttpResult(201, body);
            public static IResult Ok(object body) => new HttpResult(200, body);
        }

        public static class OpenAccountEndpoint
        {
            public static async Task<IResult> HandleAsync(
                long customerId,
                OpenAccountRequest request,
                OpenAccountHandler handler,
                Moderato.AspNetCore.ProblemDetails.IProblemFactory problems,
                CancellationToken cancellationToken)
            {
                var result = await handler.HandleAsync(new CustomerId(customerId), request, cancellationToken);

                return result.Match(
                    success: ok => Results.Created($"/banking/accounts/{ok.AccountId}", ok),
                    failure: error => error switch
                    {
                        InvalidAccountNameError e => problems.Validation(e, nameof(OpenAccountRequest.Name)),
                        _ => problems.From(error),
                    }
                );
            }
        }

        public sealed record AccountResponse(Guid AccountId, long Version);

        public sealed class GetAccountHandler
        {
            public Task<Result<AccountResponse, CustomerNotFoundError>> HandleAsync(
                AccountId accountId,
                CancellationToken cancellationToken) =>
                Task.FromResult<Result<AccountResponse, CustomerNotFoundError>>(new AccountResponse(accountId.Value, 1));
        }

        public static class GetAccountEndpoint
        {
            public static async Task<IResult> HandleAsync(Guid accountId, GetAccountHandler handler,
                Moderato.AspNetCore.ProblemDetails.IProblemFactory problems, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new AccountId(accountId), cancellationToken)).Match(
                    success: ok => Results.Ok(ok),
                    failure: error => problems.From(error)
                );
        }
        """;

    public const string Infrastructure = """
        public sealed class DbUpdateConcurrencyException : Exception;

        public interface IBankingStore
        {
            Task<CustomerAccounts?> FindAsync(long customerId, CancellationToken cancellationToken);
            Task SaveChangesAsync(CustomerAccounts customer, long expectedVersion, CancellationToken cancellationToken);
        }

        public interface IOutbox
        {
            void AddRange(IEnumerable<object> events);
        }

        internal sealed class CustomerAccountsRepository(
            IBankingStore db,
            IOutbox outbox
        ) : ICustomerAccountsRepository
        {
            public Task<CustomerAccounts?> GetAsync(CustomerId customerId, CancellationToken cancellationToken) =>
                db.FindAsync(customerId.Value, cancellationToken);

            public async Task<Result<ConcurrencyConflictError>> SaveAsync(
                CustomerAccounts customer,
                CancellationToken cancellationToken)
            {
                outbox.AddRange(customer.DequeueEvents());

                try
                {
                    await db.SaveChangesAsync(customer, customer.Version, cancellationToken);
                    return Result.Ok();
                }
                catch (DbUpdateConcurrencyException)
                {
                    return new ConcurrencyConflictError();
                }
            }
        }
        """;

    public const string All = Domain + "\n" + Application + "\n" + Api + "\n" + Infrastructure;
}
