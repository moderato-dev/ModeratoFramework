using Moderato.StronglyTypedValues;

namespace Moderato.AspNetCore.ETags.Tests;

/// <summary>A typed ID as a module declares it (generator output), to patch through its JSON converter.</summary>
[StronglyTypedId]
public readonly partial record struct CustomerId(long Value);
