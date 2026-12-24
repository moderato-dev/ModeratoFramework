using System.ComponentModel;
using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings;

// The configuration layer. Bound by hand: Microsoft.Extensions.Configuration.Binder is not part of the base framework.
internal sealed class ConfiguredSettings<TSettings>(
    SettingsDefinition<TSettings> definition,
    IConfiguration configuration
) : IConfigureNamedOptions<TSettings>
    where TSettings : class, new()
{
    public void Configure(TSettings options) => Configure(Options.DefaultName, options);

    public void Configure(string? name, TSettings options)
    {
        foreach (var value in configuration.GetSection(definition.Section).GetChildren())
        {
            var setting = definition.Settings.FirstOrDefault(
                s => string.Equals(s.Property, value.Key, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException(
                    $"Configuration '{value.Path}' is not a setting. '{definition.Section}' has: "
                    + $"{string.Join(", ", definition.Settings.Select(s => s.Property))}.");
            setting.SetValue(options, setting.IsSecret ? ReadSecret(value) : Read(value, setting.ValueType));
        }
    }

    // Never the value: the reader looks it up in the configuration.
    private static SecretReference? ReadSecret(IConfigurationSection section) =>
        string.IsNullOrEmpty(section.Value) ? null : SecretReader.InConfiguration(section.Path);

    private static object? Read(IConfigurationSection section, Type type)
    {
        if (ElementTypeOf(type) is not { } elementType)
            return Convert(section.Path, section.Value, type);

        var elements = section.GetChildren().ToList();
        var values = Array.CreateInstance(elementType, elements.Count);
        for (var i = 0; i < elements.Count; i++)
            values.SetValue(Convert(elements[i].Path, elements[i].Value, elementType), i);
        return values;
    }

    // T[] and the read-only collection interfaces an array implements.
    private static Type? ElementTypeOf(Type type)
    {
        if (type == typeof(string))
            return null;

        if (type.IsArray)
            return type.GetElementType();

        return type is { IsInterface: true, IsGenericType: true, GenericTypeArguments: [var element] }
            && type.IsAssignableFrom(element.MakeArrayType())
                ? element
                : null;
    }

    private static object? Convert(string path, string? value, Type type)
    {
        if (type == typeof(string))
            return value;

        try
        {
            return TypeDescriptor.GetConverter(type).ConvertFromString(
                null,
                CultureInfo.InvariantCulture,
                value ?? string.Empty);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new InvalidOperationException(
                $"Configuration '{path}' is not a {type.Name}: '{value}'.",
                exception);
        }
    }
}
