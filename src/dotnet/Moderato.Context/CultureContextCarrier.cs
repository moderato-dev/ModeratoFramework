using System.Globalization;

namespace Moderato.Context;

/// <summary>Carries <see cref="CultureInfo.CurrentCulture"/> and <see cref="CultureInfo.CurrentUICulture"/>.</summary>
internal sealed class CultureContextCarrier : IContextCarrier
{
    public void Capture(IDictionary<string, string> headers)
    {
        headers[ContextHeaders.Culture] = CultureInfo.CurrentCulture.Name;
        headers[ContextHeaders.UICulture] = CultureInfo.CurrentUICulture.Name;
    }

    public IDisposable Restore(IReadOnlyDictionary<string, string> headers, IServiceProvider scope)
    {
        var undo = new Undo(CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        if (Find(headers, ContextHeaders.Culture) is { } culture)
        {
            CultureInfo.CurrentCulture = culture;
        }

        if (Find(headers, ContextHeaders.UICulture) is { } uiCulture)
        {
            CultureInfo.CurrentUICulture = uiCulture;
        }

        return undo;
    }

    // An unknown culture (other host, other ICU data) keeps the current one: formatting is no reason to fail the work.
    private static CultureInfo? Find(IReadOnlyDictionary<string, string> headers, string header)
    {
        if (!headers.TryGetValue(header, out var name))
        {
            return null;
        }

        try
        {
            return CultureInfo.GetCultureInfo(name, predefinedOnly: true);
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }

    private sealed class Undo(
        CultureInfo culture,
        CultureInfo uiCulture
    ) : IDisposable
    {
        public void Dispose()
        {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }
}
