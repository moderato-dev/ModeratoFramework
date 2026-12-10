using System.Reflection;
using System.Text.Json;
using Moderato.Results.Tests.Fixtures;
using Xunit;

namespace Moderato.Results.Tests;

/// <summary>Contracts the Moderato analyzers and ProblemDetails rely on.</summary>
public sealed class AResultIsNeverIgnored
{
    public static TheoryData<Type> MustUseTypes =>
    [
        typeof(Result<,>), typeof(Result<>), typeof(Success), typeof(Success<>), typeof(Failure<>),
    ];

    [Theory]
    [MemberData(nameof(MustUseTypes))]
    public void Its_types_are_marked_must_use_for_the_analyzer(Type type) =>
        Assert.NotNull(type.GetCustomAttribute<MustUseAttribute>());

    [Fact]
    public void Serialising_a_result_throws_because_ProblemDetails_is_the_only_wire_shape()
    {
        Result<int, InvalidAccountNameError> success = 5;
        Result<int, InvalidAccountNameError> failure = new InvalidAccountNameError("empty");

        Assert.Throws<InvalidOperationException>(() => JsonSerializer.Serialize(success));
        Assert.Throws<InvalidOperationException>(() => JsonSerializer.Serialize(failure));
    }
}
