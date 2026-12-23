using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;
using Xunit.Sdk;

namespace Moderato.Testing.Integration.EntityFrameworkCore.Tests;

public sealed class BoundingEveryStringColumn
{
    [Fact]
    public void Bounded_columns_and_a_deliberate_nvarchar_max_pass()
    {
        using var services = Build<BoundedContext>();

        SchemaAssert.EveryStringColumnHasALength<BoundedContext>(services);
    }

    [Fact]
    public void Every_unbounded_string_column_is_listed_once()
    {
        using var services = Build<UnboundedContext>();

        var message = Assert.ThrowsAny<XunitException>(
            () => SchemaAssert.EveryStringColumnHasALength<UnboundedContext>(services)).Message;

        Assert.Equal(
            [
                "- column shop.Parcels.Labels: nvarchar(max)",
                "- column shop.Parcels.Note: nvarchar(max)",
                "- column shop.Parcels.Size: nvarchar(max)",
                "- column shop.Parcels.State: varchar(max)",
                "- column shop.Parcels.Street: nvarchar(max)",
            ],
            message.Split(Environment.NewLine).Where(line => line.StartsWith("- ", StringComparison.Ordinal)));
    }

    private static ServiceProvider Build<TDbContext>()
        where TDbContext : DbContext =>
        new ServiceCollection()
            .AddDbContext<TDbContext>(options => options.UseSqlServer("Server=unused"))
            .BuildServiceProvider();
}

public enum ParcelState
{
    Packed,
    Sent,
}

public sealed record ParcelSize(string Value);

public sealed class ParcelAddress
{
    public string Street { get; set; } = "";
}

public sealed class ParcelStop
{
    public string Place { get; set; } = "";
}

public sealed class Parcel
{
    public long Id { get; set; }

    public string? Note { get; set; }

    public ParcelState State { get; set; }

    public ParcelSize Size { get; set; } = new("");

    public IList<string> Labels { get; } = [];

    public ParcelAddress Address { get; set; } = new();

    public IList<ParcelStop> Stops { get; } = [];
}

/// <summary>The default length of the module template; every other string column states its length or type.</summary>
public sealed class BoundedContext(
    DbContextOptions<BoundedContext> options
) : DbContext(options)
{
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.HasDefaultSchema("shop").Entity<Parcel>(parcel =>
        {
            parcel.Property(p => p.State).HasConversion<string>().HasMaxLength(StringLengths.Code).IsUnicode(false);
            parcel.Property(p => p.Size).HasConversion(size => size.Value, value => new ParcelSize(value))
                .HasMaxLength(StringLengths.Code);
            parcel.PrimitiveCollection(p => p.Labels).HasColumnType("nvarchar(max)");
            parcel.OwnsOne(p => p.Address);
            parcel.OwnsMany(p => p.Stops, stop => stop.ToJson());
        });
}

/// <summary>Nothing states a length.</summary>
public sealed class UnboundedContext(
    DbContextOptions<UnboundedContext> options
) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.HasDefaultSchema("shop").Entity<Parcel>(parcel =>
        {
            parcel.ToTable("Parcels");
            parcel.Property(p => p.State).HasConversion<string>().IsUnicode(false);
            parcel.Property(p => p.Size).HasConversion(size => size.Value, value => new ParcelSize(value));
            parcel.PrimitiveCollection(p => p.Labels);
            parcel.OwnsOne(p => p.Address, address => address.Property(a => a.Street).HasColumnName("Street"));
            parcel.OwnsMany(p => p.Stops, stop => stop.ToJson());
        });
}
