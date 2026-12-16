using System.Text.Json;
using Microsoft.AspNetCore.JsonPatch.SystemTextJson;
using Moderato.Ids.Json;
using Moderato.Testing;

namespace Moderato.AspNetCore.ETags.Tests;

/// <summary>
/// PATCH = JSON Patch with a <c>test</c> per changed field on its original value, then <c>replace</c>. A failing <c>test</c> is a
/// conflict naming the field (409); the document is checked before anything changes.
/// </summary>
public sealed class ApplyingAJsonPatch
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    private static readonly AccountPatch Current = new()
    {
        Name = "Checking",
        Owner = new CustomerId(7),
        Tags = ["daily"],
        Address = new AddressPatch { City = "Ghent", Street = "Veldstraat 1" },
    };

    [Fact]
    public void Replaces_each_field_whose_test_holds()
    {
        var patch = Parse<AccountPatch>("""
            [ { "op": "test", "path": "/name", "value": "Checking" }, { "op": "replace", "path": "/name", "value": "Savings" } ]
            """);

        var patched = patch.ApplyWithTests(Current).AssertSuccess();

        Assert.Equal("Savings", patched.Name);
        Assert.Equal(Current.Owner, patched.Owner);
        Assert.Equal("Checking", Current.Name);
    }

    [Fact]
    public void Answers_a_conflict_naming_every_field_whose_test_fails()
    {
        var patch = Parse<AccountPatch>("""
            [ { "op": "test", "path": "/name", "value": "Old name" }, { "op": "replace", "path": "/name", "value": "Savings" },
              { "op": "test", "path": "/owner", "value": 7 }, { "op": "replace", "path": "/owner", "value": 8 },
              { "op": "test", "path": "/tags", "value": [] }, { "op": "replace", "path": "/tags", "value": ["holiday"] } ]
            """);

        var conflict = patch.ApplyWithTests(Current).AssertFailure().Is<PatchConflictError>();

        Assert.Equal(["/name", "/tags"], conflict.Fields);
        Assert.Equal("patch.conflict", conflict.Code);
    }

    [Fact]
    public void Refuses_a_replace_without_a_test_of_its_field()
    {
        var patch = Parse<AccountPatch>("""
            [ { "op": "test", "path": "/owner", "value": 7 }, { "op": "replace", "path": "/name", "value": "Savings" } ]
            """);

        var invalid = patch.ApplyWithTests(Current).AssertFailure().Is<InvalidPatchError>();

        Assert.Equal(new InvalidPatchError("/name", InvalidPatchError.TestMissing), invalid);
    }

    [Fact]
    public void Refuses_a_test_that_comes_after_its_replace()
    {
        var patch = Parse<AccountPatch>("""
            [ { "op": "replace", "path": "/name", "value": "Savings" }, { "op": "test", "path": "/name", "value": "Checking" } ]
            """);

        Assert.Equal(InvalidPatchError.TestMissing, patch.ApplyWithTests(Current).AssertFailure().Is<InvalidPatchError>().Reason);
    }

    [Fact]
    public void Accepts_the_test_of_a_parent_for_a_nested_replace()
    {
        var patch = Parse<AccountPatch>("""
            [ { "op": "test", "path": "/address", "value": { "city": "Ghent", "street": "Veldstraat 1" } },
              { "op": "replace", "path": "/address/city", "value": "Bruges" } ]
            """);

        Assert.Equal(new AddressPatch { City = "Bruges", Street = "Veldstraat 1" }, patch.ApplyWithTests(Current).AssertSuccess().Address);
    }

    [Theory]
    [InlineData("""{ "op": "add", "path": "/tags/-", "value": "holiday" }""")]
    [InlineData("""{ "op": "remove", "path": "/tags/0" }""")]
    [InlineData("""{ "op": "move", "from": "/name", "path": "/tags/0" }""")]
    [InlineData("""{ "op": "copy", "from": "/name", "path": "/tags/0" }""")]
    public void Refuses_operations_other_than_test_and_replace(string operation)
    {
        var patch = Parse<AccountPatch>($$"""[ { "op": "test", "path": "/tags", "value": ["daily"] }, {{operation}} ]""");

        Assert.Equal(InvalidPatchError.OperationNotSupported, patch.ApplyWithTests(Current).AssertFailure().Is<InvalidPatchError>().Reason);
    }

    [Fact]
    public void Refuses_a_path_the_model_does_not_have()
    {
        var patch = Parse<AccountPatch>("""
            [ { "op": "test", "path": "/nickname", "value": null }, { "op": "replace", "path": "/nickname", "value": "Sav" } ]
            """);

        Assert.Equal(new InvalidPatchError("/nickname", InvalidPatchError.PathNotFound), patch.ApplyWithTests(Current).AssertFailure().Is<InvalidPatchError>());
    }

    [Fact]
    public void Refuses_a_value_the_field_cannot_hold()
    {
        var patch = Parse<AccountPatch>("""
            [ { "op": "test", "path": "/owner", "value": 7 }, { "op": "replace", "path": "/owner", "value": "not a number" } ]
            """);

        Assert.Equal(new InvalidPatchError("/owner", InvalidPatchError.ValueInvalid), patch.ApplyWithTests(Current).AssertFailure().Is<InvalidPatchError>());
    }

    [Fact]
    public void Patches_a_typed_id_through_its_JSON_converter()
    {
        var patch = Parse<AccountPatch>("""
            [ { "op": "test", "path": "/owner", "value": 7 }, { "op": "replace", "path": "/owner", "value": 8 } ]
            """);

        Assert.Equal(new CustomerId(8), patch.ApplyWithTests(Current).AssertSuccess().Owner);
    }

    [Fact]
    public void Patches_a_whole_list_as_one_field()
    {
        var patch = Parse<AccountPatch>("""
            [ { "op": "test", "path": "/tags", "value": ["daily"] }, { "op": "replace", "path": "/tags", "value": ["daily", "holiday"] } ]
            """);

        Assert.Equal(["daily", "holiday"], patch.ApplyWithTests(Current).AssertSuccess().Tags);
    }

    [Fact]
    public void Patches_a_record_with_init_only_and_required_properties_into_a_new_instance()
    {
        var current = new AccountRecord { Name = "Checking", Owner = new CustomerId(7) };
        var patch = Parse<AccountRecord>("""
            [ { "op": "test", "path": "/name", "value": "Checking" }, { "op": "replace", "path": "/name", "value": "Savings" } ]
            """);

        Assert.Equal(current with { Name = "Savings" }, patch.ApplyWithTests(current).AssertSuccess());
        Assert.Equal("Checking", current.Name);
    }

    [Fact]
    public void Shows_that_the_library_ApplyTo_alone_ignores_missing_tests()
    {
        var model = new AccountPatch { Name = "Checking" };
        var patch = Parse<AccountPatch>("""[ { "op": "replace", "path": "/name", "value": "Savings" } ]""");

        patch.ApplyTo(model);

        Assert.Equal("Savings", model.Name);
    }

    private static JsonPatchDocument<TModel> Parse<TModel>(string json)
        where TModel : class =>
        JsonSerializer.Deserialize<JsonPatchDocument<TModel>>(json, Options)!;

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerOptions.Web);
        options.Converters.AddStronglyTypedIds(TestsStronglyTypedIds.Catalog);
        return options;
    }

    /// <summary>The supported shape: the patchable fields of a resource, filled with its current values.</summary>
    private sealed class AccountPatch
    {
        public string Name { get; set; } = string.Empty;

        public CustomerId Owner { get; set; }

        public List<string> Tags { get; set; } = [];

        public AddressPatch Address { get; set; } = new();
    }

    private sealed record AddressPatch
    {
        public string City { get; init; } = string.Empty;

        public string Street { get; init; } = string.Empty;
    }

    private sealed record AccountRecord
    {
        public required string Name { get; init; }

        public required CustomerId Owner { get; init; }
    }
}
