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

/// <summary>A value object: its primitive in the document, like an ID.</summary>
[ValueObject<decimal>]
public readonly partial record struct TicketFee
{
    private static InvalidTicketFeeError? Validate(decimal value) => value >= 0m ? null : new InvalidTicketFeeError();
}

public sealed record InvalidTicketFeeError() : Moderato.Results.InvalidError("banking.ticket-fee-invalid");
