namespace Moderato.Ids;

/// <summary>
/// Marks a <c>readonly partial record struct</c> with one positional <c>Value</c> as a strongly typed ID.
/// <c>Moderato.Ids.Generators</c> then implements <see cref="IId{TSelf, TValue}"/> and adds the ID to the assembly's catalog.
/// </summary>
/// <example><code>[Id] public readonly partial record struct CustomerId(long Value);</code></example>
[AttributeUsage(AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
public sealed class IdAttribute : Attribute;
