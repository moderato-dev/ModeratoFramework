using Banking.Domain.Customers;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.Accounts;

namespace Banking.Domain.Tests.Customers;

public sealed class RecordingThePrimaryAccount
{
    private static readonly DateTimeOffset Monday = new(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void The_first_account_opened_becomes_the_primary_account()
    {
        var customer = StoredCustomers.Active();
        var first = new AccountReference(new AccountId(Guid.CreateVersion7(Monday)), Monday);

        customer.RecordAccountOpened(first);

        Assert.Equal(first, customer.PrimaryAccount);
    }

    [Fact]
    public void A_late_event_of_an_earlier_account_still_wins_and_a_repeat_changes_nothing()
    {
        var customer = StoredCustomers.Active();
        var earlier = new AccountReference(new AccountId(Guid.CreateVersion7(Monday)), Monday);
        var later = new AccountReference(new AccountId(Guid.CreateVersion7(Monday.AddHours(1))), Monday.AddHours(1));

        customer.RecordAccountOpened(later);
        customer.RecordAccountOpened(earlier);
        customer.RecordAccountOpened(later);

        Assert.Equal(earlier, customer.PrimaryAccount);
    }

    [Theory]
    [InlineData("Ada Lovelace", true)]
    [InlineData("Zoë D'Hondt-Van Acker", true)]
    [InlineData("", false)]
    [InlineData("R2-D2", false)]
    public void A_customer_name_is_letters_and_punctuation(string name, bool isValid) =>
        Assert.Equal(isValid, CustomerName.Create(name).IsSuccess);
}
