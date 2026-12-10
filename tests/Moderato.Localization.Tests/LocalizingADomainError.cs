using Microsoft.Extensions.Options;
using Moderato.Localization.Tests.Fixtures;
using Moderato.Results;

namespace Moderato.Localization.Tests;

/// <summary>End to end: errors in Fixtures/, locale files in locales/, parameters read by the generated TestsMessages.</summary>
public sealed class LocalizingADomainError
{
    private static readonly CultureInfo Dutch = CultureInfo.GetCultureInfo("nl");

    private readonly DomainErrorLocalizer _localizer = Create(options => options.AddResources(TestsMessages.Assembly, TestsMessages.GetParameters));

    [Fact]
    public void Translates_the_error_with_its_typed_parameters()
    {
        var localized = _localizer.Localize(new MaxAccountsReachedError(Actual: 6, Maximum: 5), Dutch);

        Assert.Equal("Maximaal 5 rekeningen; u hebt er 6.", localized.Detail);
        Assert.False(localized.IsResourceNotFound);
    }

    [Fact]
    public void Returns_what_ProblemDetails_needs()
    {
        var localized = _localizer.Localize(new MaxAccountsReachedError(Actual: 6, Maximum: 5), Dutch);

        Assert.Equal("accounts.max-reached", localized.Code);
        Assert.Equal("accounts.max-reached", localized.MessageKey);
        Assert.Equal(new Dictionary<string, object?> { ["actual"] = 6, ["maximum"] = 5 }, localized.Parameters);
    }

    [Theory]
    [InlineData(AccountNameProblem.Empty, "De rekeningnaam is verplicht.")]
    [InlineData(AccountNameProblem.TooLong, "De rekeningnaam is te lang.")]
    [InlineData(AccountNameProblem.InvalidCharacters, "De rekeningnaam is ongeldig.")]
    public void Enum_parameter_is_a_kebab_case_select_key(AccountNameProblem reason, string expected)
    {
        var localized = _localizer.Localize(new InvalidAccountNameError(reason), Dutch);

        Assert.Equal(expected, localized.Detail);
    }

    [Fact]
    public void Uses_the_current_UI_culture_by_default()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr-BE");

            Assert.Equal("Le client 42 n'existe pas.", _localizer.Localize(new CustomerNotFoundError(42)).Detail);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Theory]
    [InlineData("en", "Someone else changed this data in the meantime. Reload it and try again.")]
    [InlineData("nl-BE", "Iemand anders heeft deze gegevens intussen gewijzigd. Laad ze opnieuw en probeer het nog eens.")]
    public void Framework_errors_are_translated_by_the_package(string culture, string expected)
    {
        var localized = _localizer.Localize(new ConcurrencyConflictError(), CultureInfo.GetCultureInfo(culture));

        Assert.Equal(expected, localized.Detail);
        Assert.Empty(localized.Parameters);
    }

    [Fact]
    public void Error_of_an_unregistered_module_shows_its_code()
    {
        var localized = Create(_ => { }).Localize(new MaxAccountsReachedError(Actual: 6, Maximum: 5), Dutch);

        Assert.Equal("accounts.max-reached", localized.Detail);
        Assert.True(localized.IsResourceNotFound);
        Assert.Empty(localized.Parameters);
    }

    [Fact]
    public void Error_without_a_registered_parameter_reader_shows_its_placeholders()
    {
        var localized = Create(options => options.AddResources(TestsMessages.Assembly))
            .Localize(new MaxAccountsReachedError(Actual: 6, Maximum: 5), Dutch);

        Assert.Equal("Maximaal {maximum} rekeningen; u hebt er {actual}.", localized.Detail);
    }

    private static DomainErrorLocalizer Create(Action<ModeratoLocalizationOptions> configure)
    {
        var options = new ModeratoLocalizationOptions();
        configure(options);
        var wrapped = Options.Create(options);
        return new DomainErrorLocalizer(new JsonStringLocalizerFactory(wrapped), wrapped);
    }
}
