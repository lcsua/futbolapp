using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FootballManager.Application.UseCases.Leagues.LeagueChampions;
using Microsoft.AspNetCore.Http;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace FootballManager.Api.Services
{
    /// <summary>
    /// Stores champion gallery images under wwwroot/uploads (never in the DB).
    /// Always persists a WebP original (max edge <see cref="MaxEdgePx"/>) plus a .thumb.webp.
    /// </summary>
    public static class ChampionPhotoStorage
    {
        public const int MaxEdgePx = 1920;
        public const int WebpQuality = 82;

        public static string RelativeDirectory(Guid leagueId, Guid championId)
            => Path.Combine("uploads", "leagues", leagueId.ToString(), "champions", championId.ToString());

        public static async Task<string> SaveAsync(
            Guid leagueId,
            Guid championId,
            IFormFile file,
            CancellationToken cancellationToken = default)
        {
            var relativeDir = RelativeDirectory(leagueId, championId);
            var rootDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", relativeDir);
            Directory.CreateDirectory(rootDir);

            var fileName = $"{Guid.NewGuid():N}.webp";
            var fullPath = Path.Combine(rootDir, fileName);

            try
            {
                await using var input = file.OpenReadStream();
                using var image = await Image.LoadAsync(input, cancellationToken);

                if (image.Width > MaxEdgePx || image.Height > MaxEdgePx)
                {
                    image.Mutate(ctx => ctx.Resize(new ResizeOptions
                    {
                        Size = new Size(MaxEdgePx, MaxEdgePx),
                        Mode = ResizeMode.Max
                    }));
                }

                await image.SaveAsWebpAsync(fullPath, new WebpEncoder { Quality = WebpQuality }, cancellationToken);
            }
            catch
            {
                AdvertisementImageStorage.TryDeleteFile(fullPath);
                throw new InvalidOperationException("Could not decode image.");
            }

            try
            {
                await LogoThumbnailService.GenerateThumbFromFileAsync(fullPath, cancellationToken);
            }
            catch
            {
                // The WebP original remains usable if the thumbnail cannot be written.
            }

            return $"/{relativeDir.Replace('\\', '/')}/{fileName}";
        }

        public static void TryDeleteWithThumb(string? imageUrl)
        {
            AdvertisementImageStorage.TryDeleteManaged(imageUrl);
            AdvertisementImageStorage.TryDeleteManaged(ChampionImageUrls.ThumbUrl(imageUrl));
        }
    }
}
