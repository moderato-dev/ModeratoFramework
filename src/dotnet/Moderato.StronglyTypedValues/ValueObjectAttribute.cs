namespace Moderato.StronglyTypedValues;

/// <summary>
/// Marks a <c>readonly partial record struct</c> without a parameter list as a value object wrapping one
/// <typeparamref name="TValue"/>. The author writes <c>private static TError? Validate(TValue value)</c> (<c>TError</c>
/// a specific <c>DomainError</c> record, usually an <c>InvalidError</c>) and optionally
/// <c>private static TValue Normalize(TValue value)</c>, run before <c>Validate</c>.
/// <c>Moderato.StronglyTypedValues.Generators</c>
/// adds the private constructor, <c>Value</c>, <c>IsDefault</c>, <c>Create</c> → <c>Result&lt;TSelf, TError&gt;</c>,
/// <c>TryCreate</c>, <c>From</c> (trusted), <c>IParsable</c>/<c>ISpanParsable</c>, <c>ToString()</c>, a
/// <c>[JsonConverter]</c> that validates, and the catalog entry (ADR-0042).
/// </summary>
/// <typeparam name="TValue"><see cref="string"/>, <see cref="int"/>, <see cref="long"/>, <see cref="decimal"/>,
/// <see cref="Guid"/> or <see cref="DateOnly"/>.</typeparam>
/// <example><code>
/// [ValueObject&lt;string&gt;]
/// public readonly partial record struct EmailAddress
/// {
///     private static CustomerErrors.InvalidEmailAddress? Validate(string value) =>
///         value.Length &lt;= 254 &amp;&amp; value.Contains('@') ? null : new CustomerErrors.InvalidEmailAddress();
/// }
/// </code></example>
[AttributeUsage(AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
public sealed class ValueObjectAttribute<TValue> : Attribute
    where TValue : notnull;
