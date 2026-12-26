using System.Linq.Expressions;
using System.Reflection;

namespace Moderato.Settings.Abstractions;

/// <summary>Reads which property of a settings class an expression names.</summary>
public static class SettingProperty
{
    /// <summary>The property name of <c>s =&gt; s.MaxTickets</c>.</summary>
    /// <exception cref="ArgumentException">Not a property of <typeparamref name="TSettings"/> itself.</exception>
    public static string NameOf<TSettings, TValue>(Expression<Func<TSettings, TValue>> setting)
    {
        ArgumentNullException.ThrowIfNull(setting);
        return setting.Body is MemberExpression { Member: PropertyInfo property, Expression: ParameterExpression }
            ? property.Name
            : throw new ArgumentException(
                $"'{setting}' does not name a setting: use a property of {typeof(TSettings).Name} (s => s.MaxTickets).",
                nameof(setting));
    }
}
