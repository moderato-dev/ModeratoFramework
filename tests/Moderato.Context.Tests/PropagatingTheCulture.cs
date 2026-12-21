using System.Globalization;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Context.Tests;

public sealed class PropagatingTheCulture : IDisposable
{
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
    private readonly CultureInfo _uiCulture = CultureInfo.CurrentUICulture;
    private readonly List<IServiceScope> _scopes = [];
    private readonly ServiceProvider _provider = new ServiceCollection().AddModeratoContext().BuildServiceProvider(
        validateScopes: true);

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _culture;
        CultureInfo.CurrentUICulture = _uiCulture;
        _scopes.ForEach(scope => scope.Dispose());
        _provider.Dispose();
    }

    private IReadOnlyDictionary<string, string> Capture()
    {
        using var scope = _provider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IContextPropagator>().Capture();
    }

    private IDisposable Restore(Dictionary<string, string> headers)
    {
        var scope = _provider.CreateScope();
        _scopes.Add(scope);
        return scope.ServiceProvider.GetRequiredService<IContextPropagator>().Restore(headers, scope.ServiceProvider);
    }

    [Fact]
    public void Captures_the_current_culture_and_ui_culture()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nl-BE");
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr-BE");

        var headers = Capture();

        Assert.Equal("nl-BE", headers[ContextHeaders.Culture]);
        Assert.Equal("fr-BE", headers[ContextHeaders.UICulture]);
    }

    [Fact]
    public void Restores_the_culture_and_ui_culture_until_disposed()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");

        var restored = Restore(new() { [ContextHeaders.Culture] = "nl-BE", [ContextHeaders.UICulture] = "fr-BE" });
        var during = (CultureInfo.CurrentCulture.Name, CultureInfo.CurrentUICulture.Name);
        restored.Dispose();

        Assert.Equal(("nl-BE", "fr-BE"), during);
        Assert.Equal(("en-US", "en-US"), (CultureInfo.CurrentCulture.Name, CultureInfo.CurrentUICulture.Name));
    }

    [Fact]
    public void Keeps_the_current_culture_when_none_was_captured()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");

        using var restored = Restore([]);

        Assert.Equal("en-US", CultureInfo.CurrentCulture.Name);
    }

    [Fact]
    public void Keeps_the_current_culture_when_the_captured_one_is_unknown()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");

        using var restored = Restore(new() { [ContextHeaders.Culture] = "xx-NOT-A-CULTURE-xx" });

        Assert.Equal("en-US", CultureInfo.CurrentCulture.Name);
    }
}
