using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.ProblemDetails.Tests.Fixtures;
using Moderato.Localization;
using Moderato.Results;

namespace Moderato.AspNetCore.ProblemDetails.Tests;

/// <summary>The factory on its own: what goes into a problem, before ASP.NET Core writes it.</summary>
public sealed class TheProblemFactory
{
    private readonly IProblemFactory _problems = CreateFactory(
        options => options.ErrorTypeBaseUri = new Uri(BankingApi.ErrorDocs));

    public static TheoryData<DomainError, int> ErrorsByKind => new()
    {
        { new CustomerNotFoundError(7), 404 },
        { new UnknownBranchError("XYZ"), 422 },
        { new AccountClosedError(3), 409 },
        { new MaxAccountsReachedError(Actual: 6, Maximum: 5), 422 },
        { new InvalidAccountNameError(AccountNameProblem.Empty), 400 },
        { new ConcurrencyConflictError(), 409 },
    };

    [Theory]
    [MemberData(nameof(ErrorsByKind))]
    public void From_maps_the_error_kind_to_its_status(DomainError error, int status)
    {
        var problem = Assert.IsType<ProblemHttpResult>(_problems.From(error)).ProblemDetails;

        Assert.Equal(status, problem.Status);
        Assert.Equal(error.Code, problem.Extensions["code"]);
    }

    [Fact]
    public void From_maps_a_stale_version_to_412_because_only_If_Match_causes_it()
    {
        var problem = Assert.IsType<ProblemHttpResult>(
            _problems.From(new StaleVersionError(Expected: 3, Actual: 5))).ProblemDetails;

        Assert.Equal(412, problem.Status);
    }

    [Fact]
    public void From_reads_the_case_a_union_holds()
    {
        OpenAccountError error = new CustomerNotFoundError(7);

        var problem = Assert.IsType<ProblemHttpResult>(_problems.From(error)).ProblemDetails;

        Assert.Equal(404, problem.Status);
        Assert.Equal("Customer 7 does not exist.", problem.Detail);
    }

    [Fact]
    public void From_refuses_an_error_without_a_kind_and_names_the_rule() =>
        Assert.Contains(
            "MOD0107",
            Assert.Throws<ArgumentException>(() => _problems.From(new KindlessError())).Message,
            StringComparison.Ordinal);

    [Fact]
    public void Reads_the_case_a_union_holds()
    {
        OpenAccountError error = new MaxAccountsReachedError(Actual: 6, Maximum: 5);

        var problem = Assert.IsType<ProblemHttpResult>(_problems.Create(error, 422)).ProblemDetails;

        Assert.Equal("accounts.max-reached", problem.Extensions["code"]);
        Assert.Equal(422, problem.Status);
    }

    [Fact]
    public void Adds_code_message_key_parameters_and_detail()
    {
        var problem = Assert.IsType<ProblemHttpResult>(
            _problems.Create(new CustomerNotFoundError(7), 404)).ProblemDetails;

        Assert.Equal("customers.not-found", problem.Extensions["code"]);
        Assert.Equal("customers.not-found", problem.Extensions["messageKey"]);
        Assert.Equal(new Dictionary<string, object?> { ["customerId"] = 7L }, problem.Extensions["parameters"]);
        Assert.Equal("Customer 7 does not exist.", problem.Detail);
    }

    [Fact]
    public void Type_is_the_documentation_url_plus_the_code()
    {
        var problem = Assert.IsType<ProblemHttpResult>(
            _problems.Create(new ConcurrencyConflictError(), 409)).ProblemDetails;

        Assert.Equal("https://docs.example.com/errors/concurrency.conflict", problem.Type);
    }

    [Fact]
    public void Without_a_documentation_url_the_type_is_the_status_link_of_ASP_NET_Core()
    {
        var problems = CreateFactory(_ => { });

        var problem = Assert.IsType<ProblemHttpResult>(
            problems.Create(new ConcurrencyConflictError(), 409)).ProblemDetails;

        Assert.Equal("https://tools.ietf.org/html/rfc9110#section-15.5.10", problem.Type);
    }

    [Fact]
    public void Validation_puts_the_translated_detail_on_the_field()
    {
        var result = Assert.IsType<ValidationProblem>(
            _problems.Validation(new InvalidAccountNameError(AccountNameProblem.TooLong), "Name"));

        Assert.Equal(400, result.StatusCode);
        Assert.Equal(["The account name is too long."], result.ProblemDetails.Errors["Name"]);
        Assert.Equal("accounts.name-invalid", result.ProblemDetails.Extensions["code"]);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(302)]
    [InlineData(600)]
    public void Status_must_be_an_error_status(int status) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => _problems.Create(new ConcurrencyConflictError(), status));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Validation_needs_a_field(string field) =>
        Assert.Throws<ArgumentException>(
            () => _problems.Validation(new InvalidAccountNameError(AccountNameProblem.Empty), field));

    [Fact]
    public void A_business_rule_names_the_fields_it_is_about_and_keeps_its_status()
    {
        var problem = Assert.IsType<ProblemHttpResult>(
            _problems.From(new CustomerNotFoundError(7), "Zones[1].Name", "Venue")).ProblemDetails;

        Assert.Equal(404, problem.Status);
        Assert.Equal(
            """
            [{"field":"Zones[1].Name","messageKey":"customers.not-found","parameters":{"customerId":7},"detail":"Customer 7 does not exist."},{"field":"Venue","messageKey":"customers.not-found","parameters":{"customerId":7},"detail":"Customer 7 does not exist."}]
            """,
            JsonSerializer.Serialize(problem.Extensions["fieldErrors"]));
    }

    [Fact]
    public void A_business_rule_about_the_whole_request_names_no_field()
    {
        var problem = Assert.IsType<ProblemHttpResult>(_problems.From(new CustomerNotFoundError(7))).ProblemDetails;

        Assert.DoesNotContain("fieldErrors", problem.Extensions.Keys);
    }

    [Fact]
    public void Validation_of_two_fields_puts_the_detail_on_both()
    {
        var result = Assert.IsType<ValidationProblem>(
            _problems.Validation(new InvalidAccountNameError(AccountNameProblem.TooLong), "Name", "Alias"));

        Assert.Equal(["Alias", "Name"], result.ProblemDetails.Errors.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_field_needs_a_name() =>
        Assert.Throws<ArgumentException>(() => _problems.From(new CustomerNotFoundError(7), " "));

    [Fact]
    public void Error_must_be_a_domain_error() =>
        Assert.Throws<ArgumentException>(() => _problems.Create("not an error", 422));

    private static IProblemFactory CreateFactory(Action<ModeratoProblemDetailsOptions> configure)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddModeratoProblemDetails(configure);
        services.AddModeratoLocalization(
            options => options.AddResources(TestsMessages.Assembly, TestsMessages.GetParameters));
        return services.BuildServiceProvider().GetRequiredService<IProblemFactory>();
    }
}
