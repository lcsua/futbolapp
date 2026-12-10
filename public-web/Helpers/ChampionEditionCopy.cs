using System.Text.RegularExpressions;

namespace PublicWeb.Helpers;

public static class ChampionEditionCopy
{
    /// <summary>
    /// Avoids "Clausura 2026 2026" when the championship name already includes the year.
    /// </summary>
    public static string Format(string? championshipName, int year)
    {
        var name = (championshipName ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(name))
            return year.ToString();

        if (Regex.IsMatch(name, $@"\b{year}\b"))
            return name;

        return $"{name} {year}";
    }
}
