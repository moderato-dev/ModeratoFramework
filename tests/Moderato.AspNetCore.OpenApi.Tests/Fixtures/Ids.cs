using Moderato.Ids;

namespace Moderato.AspNetCore.OpenApi.Tests.Fixtures;

[Id]
public readonly partial record struct CustomerId(long Value);

[Id]
public readonly partial record struct AccountId(Guid Value);

[Id]
public readonly partial record struct BranchNumber(int Value);

[Id]
public readonly partial record struct TicketCode(string Value);
