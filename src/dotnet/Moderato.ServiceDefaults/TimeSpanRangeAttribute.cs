using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Moderato.ServiceDefaults;

/// <summary>
/// A <see cref="TimeSpan"/> between two bounds. Replaces <c>[Range(typeof(TimeSpan), ...)]</c>: that attribute converts its bounds lazily
/// and not thread-safely on first use, so hosts that validate their options at the same moment (parallel test fixtures) fail at random.
/// The bounds here are parsed once, in the constructor.
/// </summary>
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

    /// <summary>The lower bound, as written (invariant <see cref="TimeSpan"/> format).</summary>
    public string Minimum { get; }

    /// <summary>The upper bound, as written (invariant <see cref="TimeSpan"/> format).</summary>
    public string Maximum { get; }

    public override bool IsValid(object? value) => value is not TimeSpan time || (time >= _minimum && time <= _maximum);

    public override string FormatErrorMessage(string name) =>
        string.Format(CultureInfo.InvariantCulture, ErrorMessageString, name, _minimum, _maximum);
}
