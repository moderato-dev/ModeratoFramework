using Moderato.Domain;

namespace Moderato.EntityFrameworkCore.Concurrency.Tests.Fixtures;

/// <summary>An aggregate with child entities: the version guards all of it.</summary>
public sealed class Customer : AggregateRoot
{
    private readonly List<string> _addresses;

    public Customer(string name)
    {
        Name = name;
        _addresses = [];
    }

    public Customer(long id, string name, IEnumerable<string> addresses, long version)
        : base(version)
    {
        Id = id;
        Name = name;
        _addresses = [.. addresses];
    }

    public long Id { get; }

    public string Name { get; private set; }

    public IReadOnlyList<string> Addresses => _addresses;

    public void Rename(string name) => Name = name;

    public void AddAddress(string line) => _addresses.Add(line);
}
