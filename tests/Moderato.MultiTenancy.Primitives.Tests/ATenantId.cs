using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Moderato.StronglyTypedValues;

namespace Moderato.MultiTenancy.Primitives.Tests;

public sealed class ATenantId
{
    [Fact]
    public void Is_a_guid_ordered_by_the_time_it_was_made()
    {
        var time = new FakeTimeProvider();
        var first = TenantId.New(time);
        time.Advance(TimeSpan.FromSeconds(1));
        var second = TenantId.New(time);

        Assert.Equal(7, first.Value.Version);
        Assert.True(first.Value.CompareTo(second.Value) < 0);
    }

    [Fact]
    public void Formats_and_serializes_as_the_text_of_its_guid()
    {
        var tenantId = TenantId.Parse(TestTenants.Acme, null);

        Assert.Equal(TestTenants.Acme, tenantId.ToString());
        Assert.Equal($"\"{TestTenants.Acme}\"", JsonSerializer.Serialize(tenantId));
        Assert.Equal(tenantId, JsonSerializer.Deserialize<TenantId>($"\"{TestTenants.Acme}\""));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("acme")]
    public void Is_never_read_from_a_slug(string? value) => Assert.False(TenantId.TryParse(value, null, out _));

    [Fact]
    public void Is_in_the_catalog_of_the_package_next_to_the_slug()
    {
        var visitor = new RecordingVisitor();

        MultiTenancyStronglyTypedValues.Catalog.Accept(visitor);

        Assert.Equal([typeof(TenantId)], visitor.Ids);
        Assert.Equal([typeof(TenantSlug)], visitor.ValueObjects);
    }

    private sealed class RecordingVisitor : IStronglyTypedValueVisitor
    {
        public List<Type> Ids { get; } = [];

        public List<Type> ValueObjects { get; } = [];

        public void VisitId<TId, TValue>(string? owner)
            where TId : struct, IId<TId, TValue>
            where TValue : notnull => Ids.Add(typeof(TId));

        public void VisitValueObject<TValueObject, TValue>()
            where TValueObject : struct, IValueObject<TValueObject, TValue>
            where TValue : notnull => ValueObjects.Add(typeof(TValueObject));
    }
}
