using System.Collections.Concurrent;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// The XML documentation of a type or property, read once per assembly from <c>&lt;Assembly&gt;.xml</c> next to it.
/// ASP.NET Core's own XML comment generator only covers the compilation that calls <c>AddOpenApi</c> (and its project
/// references); module contracts are in other assemblies, so they are read at runtime. No file: no docs.
/// </summary>
internal static partial class XmlDocs
{
    private static readonly ConcurrentDictionary<Assembly, IReadOnlyDictionary<string, XmlDoc>> Assemblies = new();

    public static XmlDoc? Of(MemberInfo member)
    {
        var (id, assembly) = member switch
        {
            Type type => ("T:" + Name(type), type.Assembly),
            PropertyInfo { DeclaringType: { } declaring } property => ($"P:{Name(declaring)}.{property.Name}", declaring.Assembly),
            FieldInfo { DeclaringType: { } declaring } field => ($"F:{Name(declaring)}.{field.Name}", declaring.Assembly),
            _ => (null, null),
        };
        return id is null || assembly is null ? null : Assemblies.GetOrAdd(assembly, Load).GetValueOrDefault(id);
    }

    private static string Name(Type type)
    {
        var definition = type.IsGenericType ? type.GetGenericTypeDefinition() : type;
        return (definition.FullName ?? definition.Name).Replace('+', '.');
    }

    private static IReadOnlyDictionary<string, XmlDoc> Load(Assembly assembly)
    {
        var path = string.IsNullOrEmpty(assembly.Location) ? null : Path.ChangeExtension(assembly.Location, ".xml");
        if (path is null || !File.Exists(path))
            return new Dictionary<string, XmlDoc>(StringComparer.Ordinal);

        return XDocument.Load(path).Descendants("member")
            .Where(member => member.Attribute("name") is not null)
            .GroupBy(member => member.Attribute("name")!.Value, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => new XmlDoc(Text(group.First().Element("summary")), Text(group.First().Element("example"))),
                StringComparer.Ordinal);
    }

    // <see cref="T:Ns.Type"/> → Type, <c>x</c> → x, whitespace collapsed.
    private static string? Text(XElement? element)
    {
        if (element is null)
            return null;

        var text = new StringBuilder();
        foreach (var node in element.Nodes())
        {
            text.Append(node switch
            {
                XText value => value.Value,
                XElement { Name.LocalName: "see" or "seealso" } reference => reference.Attribute("langword")?.Value
                    ?? reference.Attribute("cref")?.Value.Split('.', ':').Last()
                    ?? reference.Value,
                XElement { Name.LocalName: "paramref" or "typeparamref" } reference => reference.Attribute("name")?.Value,
                XElement other => other.Value,
                _ => string.Empty,
            });
        }

        var collapsed = Whitespace().Replace(text.ToString(), " ").Trim();
        return collapsed.Length == 0 ? null : collapsed;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}

/// <summary>The documentation of one member.</summary>
/// <param name="Summary">The summary as plain text.</param>
/// <param name="Example">The example as written.</param>
internal sealed record XmlDoc(string? Summary, string? Example);
