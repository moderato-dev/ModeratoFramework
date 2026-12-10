using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Context.Tests;

public sealed class ACurrentUserAccessor
{
    [Fact]
    public void Is_anonymous_until_a_user_is_set() => Assert.Null(new CurrentUserAccessor().UserId);

    [Fact]
    public void Holds_the_user_id_once_set()
    {
        var accessor = new CurrentUserAccessor();

        accessor.Set("user-42");

        Assert.Equal("user-42", accessor.UserId);
    }

    [Fact]
    public void Accepts_the_same_user_again()
    {
        var accessor = new CurrentUserAccessor();
        accessor.Set("user-42");

        accessor.Set("user-42");

        Assert.Equal("user-42", accessor.UserId);
    }

    [Fact]
    public void Refuses_another_user_once_set()
    {
        var accessor = new CurrentUserAccessor();
        accessor.Set("user-42");

        Assert.Throws<InvalidOperationException>(() => accessor.Set("user-43"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Rejects_an_empty_user_id(string userId) => Assert.Throws<ArgumentException>(() => new CurrentUserAccessor().Set(userId));

    [Fact]
    public void Is_the_current_user_of_its_scope()
    {
        using var provider = new ServiceCollection().AddModeratoContext().BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set("user-42");

        Assert.Equal("user-42", scope.ServiceProvider.GetRequiredService<ICurrentUser>().UserId);
    }
}
