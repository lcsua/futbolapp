using System;

namespace FootballManager.Application.UseCases.Leagues.LeagueChampions
{
    /// <summary>
    /// Matches <c>LogoThumbnailService</c>: original <c>abc.jpg</c> has thumb <c>abc.thumb.webp</c>.
    /// </summary>
    public static class ChampionImageUrls
    {
        public const string ThumbSuffix = ".thumb.webp";

        public static string? ThumbUrl(string? imageUrl)
        {
            if (string.IsNullOrWhiteSpace(imageUrl))
                return null;
            if (imageUrl.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                return null;

            // Prefer site-relative paths first: on Windows UriKind.Absolute turns
            // "/uploads/..." into file:///uploads/... and would poison thumb URLs.
            var relativeCandidate = imageUrl.StartsWith('/')
                ? imageUrl
                : imageUrl.StartsWith("uploads/", StringComparison.OrdinalIgnoreCase)
                    ? "/" + imageUrl
                    : null;
            if (relativeCandidate != null)
            {
                if (!relativeCandidate.Contains("/uploads/", StringComparison.OrdinalIgnoreCase))
                    return null;
                return ReplaceFileNameWithThumb(relativeCandidate);
            }

            if (Uri.TryCreate(imageUrl, UriKind.Absolute, out var absolute)
                && (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps))
            {
                if (!absolute.AbsolutePath.Contains("/uploads/", StringComparison.OrdinalIgnoreCase))
                    return null;
                var thumbPath = ReplaceFileNameWithThumb(absolute.AbsolutePath);
                return thumbPath == null ? null : absolute.GetLeftPart(UriPartial.Authority) + thumbPath;
            }

            return null;
        }

        private static string? ReplaceFileNameWithThumb(string absolutePath)
        {
            var slash = absolutePath.LastIndexOf('/');
            if (slash < 0 || slash == absolutePath.Length - 1)
                return null;

            var file = absolutePath[(slash + 1)..];
            if (file.EndsWith(ThumbSuffix, StringComparison.OrdinalIgnoreCase))
                return absolutePath;

            var dot = file.LastIndexOf('.');
            var name = dot > 0 ? file[..dot] : file;
            return absolutePath[..(slash + 1)] + name + ThumbSuffix;
        }
    }
}
