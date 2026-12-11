using System.ComponentModel.DataAnnotations;
using Moderato.ServiceDefaults;

// Workaround for framework-gaps.md "RangeAttribute race": warm the validation attributes before class fixtures start hosts in parallel.
[assembly: AssemblyFixture(typeof(Reservations.IntegrationTests.Fixtures.RangeAttributeWarmUp))]

namespace Reservations.IntegrationTests.Fixtures;

/// <summary>
/// <see cref="RangeAttribute"/> converts its limits lazily and not thread-safely; the host validates
/// <see cref="ModeratoServiceDefaultsOptions"/> (TimeSpan ranges) at start-up, so parallel class fixtures can fail with
/// "Unable to cast TimeSpan to String". Validating the options graph once, before any host starts, converts the limits.
/// </summary>
public sealed class RangeAttributeWarmUp
{
    public RangeAttributeWarmUp() => Validate(new ModeratoServiceDefaultsOptions(), depth: 0);

    private static void Validate(object instance, int depth)
    {
        Validator.TryValidateObject(instance, new ValidationContext(instance), validationResults: null, validateAllProperties: true);
        if (depth == 3) return;
        foreach (var property in instance.GetType().GetProperties())
        {
            if (property.GetIndexParameters().Length > 0 || !property.PropertyType.IsClass || property.PropertyType == typeof(string)) continue;
            if (property.PropertyType.Namespace?.StartsWith("Moderato", StringComparison.Ordinal) != true) continue;
            if (property.GetValue(instance) is { } value) Validate(value, depth + 1);
        }
    }
}
