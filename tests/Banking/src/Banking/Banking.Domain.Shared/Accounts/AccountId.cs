using Moderato.StronglyTypedValues;

namespace Banking.Domain.Shared.Accounts;

// <snippet:account-id>
// Guid: needed before the insert (Location, event, idempotent replay); SqlServerSequential: clustered key PK_Accounts.
[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct AccountId(Guid Value);
// </snippet:account-id>
