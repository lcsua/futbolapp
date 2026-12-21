using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace FootballManager.Application.UseCases.Leagues.AnnualFinals
{
    public sealed record AnnualTitleSide(Guid TeamId, string TeamName, string? LogoUrl);

    public sealed record AnnualTitleSource(int Year, string ChampionshipName, string DivisionName, Guid? DivisionId, AnnualTitleSide Team);

    public static class AnnualFinalBoard
    {
        public const string AnnualName = "Anual";

        public static bool IsApertura(string? name) => Contains(name, "apertura");
        public static bool IsClausura(string? name) => Contains(name, "clausura");
        public static bool IsAnnual(string? name) => string.Equals(Normalize(name), "anual", StringComparison.Ordinal);

        public static string DivisionKey(string? name)
        {
            var value = Normalize(name);
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            var decomposed = value.Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder(decomposed.Length);
            foreach (var ch in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                    builder.Append(ch);
            }

            return builder.ToString().Normalize(NormalizationForm.FormC);
        }

        public static IReadOnlyList<AnnualPairing> Pair(IReadOnlyList<AnnualTitleSource> titles)
        {
            return titles
                .Where(title => IsApertura(title.ChampionshipName) || IsClausura(title.ChampionshipName))
                .GroupBy(title => (title.Year, Key: DivisionKey(title.DivisionName)))
                .Where(group => !string.IsNullOrEmpty(group.Key.Key))
                .Select(group =>
                {
                    var apertura = group.LastOrDefault(title => IsApertura(title.ChampionshipName));
                    var clausura = group.LastOrDefault(title => IsClausura(title.ChampionshipName));
                    if (apertura == null || clausura == null)
                        return null;
                    var division = clausura.DivisionName;
                    var divisionId = clausura.DivisionId ?? apertura.DivisionId;
                    return new AnnualPairing(group.Key.Year, division, group.Key.Key, divisionId, apertura.Team, clausura.Team);
                })
                .Where(pair => pair != null)
                .Cast<AnnualPairing>()
                .OrderByDescending(pair => pair.Year)
                .ThenBy(pair => pair.DivisionName)
                .ToList();
        }

        private static bool Contains(string? name, string token)
        {
            var value = Normalize(name);
            return value.Contains(token, StringComparison.Ordinal);
        }

        private static string Normalize(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return string.Empty;
            var collapsed = string.Join(' ', name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries));
            return collapsed.ToLowerInvariant();
        }
    }

    public sealed record AnnualPairing(
        int Year,
        string DivisionName,
        string DivisionKey,
        Guid? DivisionId,
        AnnualTitleSide Apertura,
        AnnualTitleSide Clausura)
    {
        public bool SameChampion => Apertura.TeamId == Clausura.TeamId;
    }
}
