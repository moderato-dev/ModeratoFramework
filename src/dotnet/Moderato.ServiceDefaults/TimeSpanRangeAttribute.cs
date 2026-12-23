using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Moderato.ServiceDefaults;

// [Range(typeof(TimeSpan), ...)] converts its bounds lazily and not thread-safely: hosts validating at the same moment
// (parallel fixtures) fail at random.
[AttributeUsage(AttributeTargets.Property)]
internal sealed class TimeSpanRangeAttribute : ValidationAttribute
{
    private readonly TimeSpan _minimum;
    private readonly TimeSpan _maximum;

    public TimeSpanRangeAttribute(string minimum, string maximum)
        : base("The field {0} must be between {1} and {2}.")
    {
        Minimum = minimum;
        Maximum = maximum;
        _minimum = TimeSpan.Parse(minimum, CultureInfo.InvariantCulture);
        _maximum = TimeSpan.Parse(maximum, CultureInfo.InvariantCulture);
    }

    public string Minimum { get; }

    public string Maximum { get; }

    public override bool IsValid(object? value) => value is not TimeSpan time || (time >= _minimum && time <= _maximum);

    public override string FormatErrorMessage(string name) =>
        string.Format(CultureInfo.InvariantCulture, ErrorMessageString, name, _minimum, _maximum);
}
