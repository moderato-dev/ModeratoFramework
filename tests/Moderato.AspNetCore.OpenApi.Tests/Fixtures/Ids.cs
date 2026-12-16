using Moderato.StronglyTypedValues;

namespace Moderato.AspNetCore.OpenApi.Tests.Fixtures;

[StronglyTypedId]
public readonly partial record struct CustomerId(long Value);

[StronglyTypedId(GuidKind.V7)]
public readonly partial record struct AccountId(Guid Value);

[StronglyTypedId]
public readonly partial record struct BranchNumber(int Value);

[StronglyTypedId]
public readonly partial record struct TicketCode(string Value);
