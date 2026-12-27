using System.Diagnostics.CodeAnalysis;

namespace Moderato.Contracts;

/// <summary>What a read asks: a record that names its answer. In <c>Application.Contracts</c> when another module may
/// ask it.</summary>
/// <typeparam name="TResult">The answer, for example <c>Result&lt;OrderResponse, OrderErrors.NotFound&gt;</c>.</typeparam>
[SuppressMessage(
    "Design",
    "CA1040:Avoid empty interfaces",
    Justification = "Marker type: ties a query to its answer, so a handler cannot answer something else.")]
public interface IQuery<TResult>;
