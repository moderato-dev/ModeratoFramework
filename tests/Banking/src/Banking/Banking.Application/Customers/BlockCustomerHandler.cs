using Banking.Application.Contracts.Customers.Responses;
using Banking.Domain.Customers;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Application.Customers;

public sealed record BlockCustomerCommand(CustomerId CustomerId);

public sealed class BlockCustomerHandler(
    ICustomerRepository customers,
    IAuditScopeFactory audits
) : ICommandHandler<BlockCustomerCommand, Result<CustomerResponse, BlockCustomerError>>
{
    public async Task<Result<CustomerResponse, BlockCustomerError>> HandleAsync(
        BlockCustomerCommand command,
        CancellationToken cancellationToken)
    {
        var customer = await customers.GetAsync(command.CustomerId, cancellationToken);
        if (customer is null)
            return new CustomerErrors.NotFound(command.CustomerId);

        customer.Block();
        using var audit = audits.Begin("audit.customers.blocked");

        var saved = await customers.SaveAsync(customer, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return customer.ToResponse();
    }
}
