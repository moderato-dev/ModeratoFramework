using Moderato.Results;

namespace Moderato.Testing;

/// <summary>
/// A failed result, unwrapped from its union; names the case the test expects. Created by
/// <see cref="ResultAssertions"/>.
/// </summary>
public sealed class FailureAssertion
{
    internal FailureAssertion(DomainError actual) => Actual = actual;

    /// <summary>The error the result failed with, whatever case it is.</summary>
    public DomainError Actual { get; }

    /// <summary>
    /// Asserts that the failure is a <typeparamref name="TCase"/>; the message shows expected and actual case.
    /// </summary>
    /// <typeparam name="TCase">The expected error.</typeparam>
    /// <returns>The error, for assertions on its parameters.</returns>
    public TCase Is<TCase>()
        where TCase : DomainError =>
        Actual as TCase
        ?? throw ResultAssertions.Fail(
            $"Expected a failure with {typeof(TCase).Name}, but the result failed with {Actual}.");
}
