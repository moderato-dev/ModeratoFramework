using Moderato.StronglyTypedValues;

namespace Banking.Domain.Shared.Accounts;

// <snippet:account-id>
// Guid: needed before the insert (Location, event, idempotent replay); SqlServerSequential: clustered key PK_Accounts.
/// <summary>
/// An account's ID: a <see cref="Guid"/>, because the ID is needed before the insert (the <c>Location</c> of the 201,
/// the <c>AccountOpened</c> event, the idempotent replay). <see cref="GuidKind.SqlServerSequential"/>: it is the
/// clustered primary key of <c>Accounts</c>, and SQL Server does not sort a version 7 Guid in creation order. The
/// generator adds <c>New(TimeProvider)</c>.
/// </summary>
[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct AccountId(Guid Value);
// </snippet:account-id>
