using System.Text.Json.Nodes;

namespace Moderato.Cli.Tests;

public sealed class MirroringTheTemplateParameters
{
    // Set by the CLI itself, never asked: the template version is the tool version.
    private static readonly string[] SetByTheCli = ["moderatoVersion"];

    private static JsonObject Symbols() =>
        JsonNode.Parse(Repo.Read("templates", "app", ".template.config", "template.json"))!["symbols"]!.AsObject();

    [Fact]
    public void Every_parameter_of_the_app_template_is_in_the_schema_or_set_by_the_cli()
    {
        var parameters = Symbols().Where(s => (string?)s.Value!["type"] == "parameter").Select(s => s.Key).Order();
        var mapped = AppSchema.Load().Properties.Select(
            p => p.TemplateParameter).OfType<string>().Concat(SetByTheCli).Order();

        Assert.Equal(parameters, mapped);
    }

    [Fact]
    public void A_mapped_property_has_the_template_type_and_default()
    {
        var symbols = Symbols();
        foreach (var property in AppSchema.Load().Properties.Where(p => p.TemplateParameter is not null))
        {
            var symbol = symbols[property.TemplateParameter!]!;
            Assert.Equal((string?)symbol["datatype"] == "bool" ? "boolean" : "string", property.Type);
            Assert.Equal((string?)symbol["defaultValue"], property.Default?.ToJsonString().Trim('"'));
        }
    }

    [Fact]
    public void A_choice_property_has_the_template_choices()
    {
        var symbols = Symbols();
        foreach (var property in AppSchema.Load().Properties.Where(
            p => p.TemplateParameter is not null && (string?)symbols[p.TemplateParameter]!["datatype"] == "choice"))
            Assert.Equal(
                symbols[property.TemplateParameter!]!["choices"]!.AsArray().Select(c => (string)c!["choice"]!),
                property.Enum);
    }

    [Fact]
    public void A_required_template_parameter_is_required_in_the_schema()
    {
        var schema = AppSchema.Load();
        var required = Symbols().Where(s => s.Value!["isRequired"] is not null).Select(s => s.Key).ToArray();

        Assert.NotEmpty(required);
        Assert.All(
            required,
            parameter => Assert.True(
                schema.IsRequired(schema.Properties.Single(p => p.TemplateParameter == parameter)),
                parameter));
    }

    [Fact]
    public void A_template_parameter_required_on_a_condition_is_required_unless_that_parameter_is_set()
    {
        var conditions = AppSchema.Load().Properties
            .Where(p => p.TemplateParameter is not null && p.Unless is not null && p.Default is null)
            .ToDictionary(p => p.TemplateParameter!, p => $"(!{p.Unless})");

        Assert.Equal(
            conditions,
            Symbols()
                .Where(s => s.Value!["isRequired"]?.GetValueKind() == System.Text.Json.JsonValueKind.String)
                .ToDictionary(s => s.Key, s => (string)s.Value!["isRequired"]!));
    }

    [Fact]
    public void The_flag_of_a_mapped_property_is_the_long_name_of_the_template_option()
    {
        var host = JsonNode.Parse(Repo.Read("templates", "app", ".template.config", "dotnetcli.host.json"))![
            "symbolInfo"]!;
        foreach (var property in AppSchema.Load().Properties.Where(p => p.TemplateParameter is not null))
            Assert.Equal($"--{(string?)host[property.TemplateParameter!]!["longName"]}", property.Flag);
    }

    [Fact]
    public void Every_property_has_a_description_and_an_asked_property_a_default_or_is_required()
    {
        var schema = AppSchema.Load();
        foreach (var property in schema.Properties)
        {
            Assert.False(string.IsNullOrWhiteSpace(property.Description), property.Name);
            if (property.Ask is not null)
                Assert.True(property.Default is not null || schema.IsRequired(property), property.Name);
        }
    }
}
