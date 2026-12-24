using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.SafeDepositBoxes;
using Moderato.Domain;

namespace Banking.Domain.SafeDepositBoxes;

public sealed class SafeDepositBox : AggregateRoot
{
    private SafeDepositBox(SafeDepositBoxId id, CustomerId customerId, int number, long version)
        : base(version)
    {
        Id = id;
        CustomerId = customerId;
        Number = number;
    }

    public SafeDepositBoxId Id { get; private set; }

    public CustomerId CustomerId { get; private set; }

    public int Number { get; private set; }

    public static SafeDepositBox Rent(CustomerId customerId, int number, TimeProvider time) =>
        new(SafeDepositBoxId.New(time), customerId, number, version: 0);
}
