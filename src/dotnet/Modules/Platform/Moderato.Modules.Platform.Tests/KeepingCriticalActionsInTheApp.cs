using Moderato.Authorization;
using Moderato.Modules.Platform.Application;

namespace Moderato.Modules.Platform.Tests;

public sealed class KeepingCriticalActionsInTheApp
{
    [Theory]
    [InlineData(typeof(ReplayDeadLetter))]
    [InlineData(typeof(DiscardDeadLetter))]
    public void Replay_and_discard_are_only_in_the_app_so_no_AI_client_reaches_them(Type useCase) =>
        Assert.NotNull(Attribute.GetCustomAttribute(useCase, typeof(OnlyInAppAttribute)));

    [Fact]
    public void Listing_and_viewing_are_not_marked_so_the_screens_work() =>
        Assert.All(
            [typeof(SearchDeadLetters), typeof(ViewDeadLetterContent)],
            useCase => Assert.Null(Attribute.GetCustomAttribute(useCase, typeof(OnlyInAppAttribute))));
}
