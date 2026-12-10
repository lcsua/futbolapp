using System;

namespace FootballManager.Application.UseCases.Leagues.LeagueChampions
{
    /// <summary>
    /// Matches <c>LogoThumbnailService</c>: original <c>abc.jpg</c> has thumb <c>abc.thumb.webp</c>.
    /// </summary>
    public static class ChampionImageUrls
    {
        public const string ThumbSuffix = ".thumb.webp";

        /// <summary>
        /// Returns a browser-safe site-relative or http(s) uploads URL.
        /// Strips poisoned <c>file:///</c> / Windows absolute paths back to <c>/uploads/...</c>.
        /// </summary>
        public static string? NormalizeUploadUrl(string? imageUrl)
        {
            if (string.IsNullOrWhiteSpace(imageUrl))
                return null;

            var url = imageUrl.Trim();
            if (url.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                return null;

            if (url.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            {
                var path = url;
                if (Uri.TryCreate(url, UriKind.Absolute, out var fileUri))
                    path = fileUri.AbsolutePath ?? string.Empty;
                return ExtractUploadsPath(path);
            }

            // Windows absolute path accidentally persisted (e.g. C:\...\wwwroot\uploads\...).
            if (url.Length >= 3 && char.IsLetter(url[0]) && url[1] == ':' && (url[2] == '\\' || url[2] == '/'))
                return ExtractUploadsPath(url.Replace('\\', '/'));

            if (url.StartsWith('/'))
            {
                if (!url.Contains("/uploads/", StringComparison.OrdinalIgnoreCase))
                    return null;
                return url.Replace('\\', '/');
            }

            if (url.StartsWith("uploads/", StringComparison.OrdinalIgnoreCase))
                return "/" + url.Replace('\\', '/');

            if (Uri.TryCreate(url, UriKind.Absolute, out var absolute)
                && (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps))
            {
                if (!absolute.AbsolutePath.Contains("/uploads/", StringComparison.OrdinalIgnoreCase))
                    return null;
                return absolute.GetLeftPart(UriPartial.Authority) + absolute.AbsolutePath + absolute.Query;
            }

            return null;
        }

        public static string? ThumbUrl(string? imageUrl)
        {
            var normalized = NormalizeUploadUrl(imageUrl);
            if (normalized == null)
                return null;

            if (Uri.TryCreate(normalized, UriKind.Absolute, out var absolute)
                && (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps))
            {
                var thumbPath = ReplaceFileNameWithThumb(absolute.AbsolutePath);
                return thumbPath == null ? null : absolute.GetLeftPart(UriPartial.Authority) + thumbPath;
            }

            return ReplaceFileNameWithThumb(normalized);
        }

        private static string? ExtractUploadsPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;
            var normalized = path.Replace('\\', '/');
            var idx = normalized.IndexOf("/uploads/", StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
                return null;
            return normalized[idx..];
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
