#region

using Microsoft.Extensions.Localization;
using System.Globalization;

#endregion

namespace CinemaTicketingSystem.Presentation.API.Localization;

public class JsonStringLocalizer(IDictionary<string, string> localizedStrings) : IStringLocalizer
{
    public LocalizedString this[string name]
        => new(name, localizedStrings.TryGetValue(name, out string? value) ? value : name,
            !localizedStrings.ContainsKey(name));

    public LocalizedString this[string name, params object[] arguments]
    {
        get
        {
            string format = localizedStrings.TryGetValue(name, out string? value1) ? value1 : name;
            string value = string.Format(format, arguments);
            return new LocalizedString(name, value, !localizedStrings.ContainsKey(name));
        }
    }

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
    {
        return localizedStrings.Select(pair => new LocalizedString(pair.Key, pair.Value, false));
    }

    public IStringLocalizer WithCulture(CultureInfo culture)
    {
        return this;
    }
}