namespace Moderato.Results;

/// <summary>
/// A value of this type must be used: discarding it (an expression statement, or <c>_ =</c>) loses an error.
/// The Moderato analyzers report a discarded value of a marked type, also when it is the result of an awaited task.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class MustUseAttribute : Attribute
{
}
