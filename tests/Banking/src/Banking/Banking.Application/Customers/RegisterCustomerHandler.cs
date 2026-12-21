using Banking.Application.Contracts.Customers;
using Banking.Domain.Customers;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Moderato.Results;

namespace Banking.Application.Customers;

/// <summary>Registers a customer after the sanctions screening.</summary>
public sealed class RegisterCustomerHandler(ICustomerRepository customers, ISanctionsScreening screening)
{
    /// <summary>Registers the customer.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>The new customer's ID, or why it cannot be registered.</returns>
    public async Task<Result<RegisterCustomerResponse, RegisterCustomerError>> HandleAsync(
        RegisterCustomerRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var name = CustomerName.Create(request.Name);
        if (name.IsFailure) return (RegisterCustomerError)name.Error;

        if (await screening.IsListedAsync(name.Value, cancellationToken))
            return (RegisterCustomerError)new CustomerSanctionedError();

        var customer = Customer.Register(name.Value, request.OnlineBankingUserId);
        var customerId = await customers.AddAsync(customer, cancellationToken);
        return new RegisterCustomerResponse { CustomerId = customerId };
    }
}
