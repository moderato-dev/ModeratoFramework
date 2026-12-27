using Banking.Application.Contracts.Customers.Requests;
using Banking.Application.Contracts.Customers.Responses;
using Banking.Domain.Customers;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Application.Customers;

public sealed class RegisterCustomerHandler(
    ICustomerRepository customers,
    ISanctionsScreening screening,
    IAuditScopeFactory audits
) : ICommandHandler<RegisterCustomerRequest, Result<RegisterCustomerResponse, RegisterCustomerError>>
{
    public async Task<Result<RegisterCustomerResponse, RegisterCustomerError>> HandleAsync(
        RegisterCustomerRequest command,
        CancellationToken cancellationToken)
    {
        var name = CustomerName.Create(command.Name);
        if (name.IsFailure)
            return name.Failure;

        if (await screening.IsListedAsync(name.Value, cancellationToken))
            return new CustomerErrors.Sanctioned();

        var customer = Customer.Register(name.Value, command.OnlineBankingUserId);
        using var audit = audits.Begin("audit.customers.registered");

        var customerId = await customers.AddAsync(customer, cancellationToken);
        return new RegisterCustomerResponse { CustomerId = customerId };
    }
}
