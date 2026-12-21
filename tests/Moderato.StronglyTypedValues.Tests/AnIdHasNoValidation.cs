using System.Text.Json;
using Moderato.StronglyTypedValues.Tests.Fixtures;

namespace Moderato.StronglyTypedValues.Tests;

/// <summary>
/// An ID accepts every value of its type: <c>From</c>, parsing and JSON never reject one (ADR-0023). A value with rules
/// is a value object, not an ID.
/// </summary>
public sealed class AnIdHasNoValidation
{
    [Fact]
    public void From_accepts_an_empty_string_and_an_empty_guid()
    {
        Assert.Equal(string.Empty, TenantId.From(string.Empty).Value);
        Assert.Equal(Guid.Empty, AccountId.From(Guid.Empty).Value);
        Assert.Equal(-1, CustomerId.From(-1).Value);
    }

    [Fact]
    public void Parsing_accepts_an_empty_string_and_an_empty_guid()
    {
        Assert.True(TenantId.TryParse(string.Empty, null, out var tenant));
        Assert.Equal(TenantId.From(string.Empty), tenant);
        Assert.Equal(new AccountId(Guid.Empty), AccountId.Parse(Guid.Empty.ToString(), null));
    }

    [Fact]
    public void Json_accepts_an_empty_string_and_an_empty_guid()
    {
        Assert.Equal(TenantId.From(string.Empty), JsonSerializer.Deserialize<TenantId>("\"\""));
        Assert.Equal(new AccountId(Guid.Empty), JsonSerializer.Deserialize<AccountId>($"\"{Guid.Empty}\""));
    }
}
