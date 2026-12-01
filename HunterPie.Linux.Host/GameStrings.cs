using HunterPie.Core.Client.Localization;

namespace HunterPie.Linux.Host;

/// <summary>Localized names for monster parts/ailments, same XPaths the WPF converters use.</summary>
public sealed class GameStrings(ILocalizationRepository localization)
{
    private readonly Dictionary<string, string> _cache = new();

    public string Part(string id) =>
        Lookup($"//Strings/Monsters/Shared/Part[@Id='{id}']", id);

    public string Ailment(string id) =>
        Lookup($"//Strings/Ailments/*/Ailment[@Id='{id}']", id);

    private string Lookup(string xpath, string fallback)
    {
        lock (_cache)
        {
            if (_cache.TryGetValue(xpath, out string? cached))
                return cached;

            string value = localization.ExistsBy(xpath) ? localization.FindStringBy(xpath) : Prettify(fallback);
            _cache[xpath] = value;
            return value;
        }
    }

    // "PART_LEFT_WING" -> "Left wing"
    private static string Prettify(string id)
    {
        string s = id;
        foreach (string prefix in new[] { "PART_", "AILMENT_", "STATUS_" })
            if (s.StartsWith(prefix))
                s = s[prefix.Length..];

        s = s.Replace('_', ' ').ToLowerInvariant();
        return s.Length == 0 ? id : char.ToUpperInvariant(s[0]) + s[1..];
    }
}
