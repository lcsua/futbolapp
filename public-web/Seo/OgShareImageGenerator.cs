using Microsoft.Extensions.Caching.Memory;
using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace PublicWeb.Seo;

public sealed class OgShareImageGenerator
{
    public const int Width = 1200;
    public const int Height = 630;

    private static readonly Color Navy = Color.ParseHex("0F172A");
    private static readonly Color ChampNight = Color.ParseHex("111C2B");
    private static readonly Color ChampGold = Color.ParseHex("E9C46A");
    private static readonly Color White = Color.ParseHex("F8FAFC");
    private static readonly Color Muted = Color.ParseHex("E2E8F0");

    private readonly FontFamily _family;
    private readonly IMemoryCache _cache;
    private readonly byte[]? _bgBytes;
    private readonly byte[]? _trophyBytes;

    public OgShareImageGenerator(IWebHostEnvironment env, IMemoryCache cache)
    {
        _cache = cache;
        _family = LoadFamily(env);
        _bgBytes = LoadBackgroundBytes(env);
        _trophyBytes = LoadTrophyBytes(env);
    }

    public byte[] Render(string kind, string divisionName, string leagueName, string? seasonName)
    {
        var headline = PublicShareLinks.Headline(kind);
        var league = Clip(leagueName, 64);
        var season = Clip(seasonName ?? "", 40);

        if (string.Equals(kind, "campeones", StringComparison.OrdinalIgnoreCase))
        {
            var edition = Clip(divisionName, 40);
            var key = $"og-champ|{headline}|{edition}|{league}";
            return _cache.GetOrCreate(key, entry =>
            {
                entry.SlidingExpiration = TimeSpan.FromHours(12);
                return DrawChampions(headline, edition, league);
            })!;
        }

        var division = Clip($"División {Clip(divisionName, 28)}", 36);
        var keyStd = $"og4|{headline}|{division}|{league}|{season}";

        return _cache.GetOrCreate(keyStd, entry =>
        {
            entry.SlidingExpiration = TimeSpan.FromHours(12);
            return string.Equals(kind, "predicciones", StringComparison.OrdinalIgnoreCase)
                ? DrawStats(headline, division, league, season)
                : Draw(headline, division, league, season);
        })!;
    }

    private byte[] Draw(string headline, string division, string league, string season)
    {
        using var image = new Image<Rgba32>(Width, Height, Navy);
        image.Mutate(ctx =>
        {
            DrawBackground(ctx);
            DrawRightScrim(ctx);

            var title = _family.CreateFont(64, FontStyle.Bold);
            var divFont = _family.CreateFont(42, FontStyle.Bold);
            var body = _family.CreateFont(26, FontStyle.Regular);
            var small = _family.CreateFont(22, FontStyle.Regular);

            const float x = 560;
            DrawShadowed(ctx, headline, title, White, x, 70);
            DrawShadowed(ctx, division, divFont, White, x, 155);

            var leagueOptions = new RichTextOptions(body)
            {
                Origin = new PointF(x, 240),
                WrappingLength = 580,
                LineSpacing = 1.15f
            };
            ctx.DrawText(leagueOptions, league, Muted);

            if (!string.IsNullOrWhiteSpace(season))
                DrawShadowed(ctx, season, small, Muted, x, 330);
        });

        using var ms = new MemoryStream();
        image.Save(ms, new JpegEncoder { Quality = 82 });
        return ms.ToArray();
    }

    private byte[] DrawChampions(string headline, string edition, string league)
    {
        using var image = new Image<Rgba32>(Width, Height, ChampNight);
        image.Mutate(ctx =>
        {
            // Soft gold glow behind the trophy.
            ctx.Fill(
                new RadialGradientBrush(
                    new PointF(280, 300),
                    260f,
                    GradientRepetitionMode.None,
                    new ColorStop(0f, Color.FromRgba(233, 196, 106, 90)),
                    new ColorStop(1f, Color.FromRgba(17, 28, 43, 0))),
                new RectangularPolygon(0, 0, 560, Height));

            DrawTrophy(ctx);

            var title = _family.CreateFont(54, FontStyle.Bold);
            var editionFont = _family.CreateFont(36, FontStyle.Bold);
            var body = _family.CreateFont(26, FontStyle.Regular);
            const float x = 560;
            DrawShadowed(ctx, headline, title, White, x, 150);
            if (!string.IsNullOrWhiteSpace(edition))
                DrawShadowed(ctx, edition, editionFont, ChampGold, x, 240);

            var leagueOptions = new RichTextOptions(body)
            {
                Origin = new PointF(x, string.IsNullOrWhiteSpace(edition) ? 250 : 320),
                WrappingLength = 560,
                LineSpacing = 1.15f
            };
            ctx.DrawText(leagueOptions, league, Muted);
            DrawShadowed(ctx, "MiLiga", _family.CreateFont(22, FontStyle.Bold), ChampGold, x, 520);
        });

        using var ms = new MemoryStream();
        image.Save(ms, new JpegEncoder { Quality = 82 });
        return ms.ToArray();
    }

    private void DrawTrophy(IImageProcessingContext ctx)
    {
        if (_trophyBytes == null || _trophyBytes.Length == 0)
            return;

        using var trophy = Image.Load<Rgba32>(_trophyBytes);
        const int maxH = 420;
        trophy.Mutate(x => x.Resize(new ResizeOptions
        {
            Size = new Size(maxH, maxH),
            Mode = ResizeMode.Max
        }));
        var x = Math.Max(40, (520 - trophy.Width) / 2);
        var y = Math.Max(40, (Height - trophy.Height) / 2);
        ctx.DrawImage(trophy, new Point(x, y), 1f);
    }

    private byte[] DrawStats(string headline, string division, string league, string season)
    {
        using var image = new Image<Rgba32>(Width, Height, Navy);
        var green = Color.ParseHex("22C55E");
        var track = Color.ParseHex("1E293B");
        image.Mutate(ctx =>
        {
            var widths = new[] { 430f, 300f, 190f, 120f };
            for (var i = 0; i < widths.Length; i++)
            {
                var y = 150f + i * 78f;
                ctx.Fill(track, new RectangularPolygon(72, y, 460, 42));
                ctx.Fill(green, new RectangularPolygon(72, y, widths[i], 42));
            }

            var caption = _family.CreateFont(22, FontStyle.Regular);
            DrawShadowed(ctx, "Estimación estadística", caption, Muted, 72, 470);

            var title = _family.CreateFont(64, FontStyle.Bold);
            var divFont = _family.CreateFont(42, FontStyle.Bold);
            var body = _family.CreateFont(26, FontStyle.Regular);
            var small = _family.CreateFont(22, FontStyle.Regular);
            const float x = 620;
            DrawShadowed(ctx, headline, title, White, x, 150);
            DrawShadowed(ctx, division, divFont, White, x, 240);
            var leagueOptions = new RichTextOptions(body)
            {
                Origin = new PointF(x, 320),
                WrappingLength = 500,
                LineSpacing = 1.15f
            };
            ctx.DrawText(leagueOptions, league, Muted);
            if (!string.IsNullOrWhiteSpace(season))
                DrawShadowed(ctx, season, small, Muted, x, 420);
        });

        using var ms = new MemoryStream();
        image.Save(ms, new JpegEncoder { Quality = 82 });
        return ms.ToArray();
    }

    private void DrawBackground(IImageProcessingContext ctx)
    {
        if (_bgBytes == null || _bgBytes.Length == 0)
            return;

        using var bg = Image.Load<Rgba32>(_bgBytes);
        bg.Mutate(x => x.Resize(new ResizeOptions
        {
            Size = new Size(Width, Height),
            Mode = ResizeMode.Crop,
            Position = AnchorPositionMode.Left
        }));
        ctx.DrawImage(bg, new Point(0, 0), 1f);
    }

    private static void DrawRightScrim(IImageProcessingContext ctx)
    {
        var brush = new LinearGradientBrush(
            new PointF(420, 0),
            new PointF(820, 0),
            GradientRepetitionMode.None,
            new ColorStop(0f, Color.FromRgba(15, 23, 42, 0)),
            new ColorStop(1f, Color.FromRgba(15, 23, 42, 150)));
        ctx.Fill(brush, new RectangularPolygon(0, 0, Width, Height));
    }

    private static void DrawShadowed(
        IImageProcessingContext ctx,
        string text,
        Font font,
        Color color,
        float x,
        float y)
    {
        ctx.DrawText(text, font, Color.FromRgba(0, 0, 0, 150), new PointF(x + 2, y + 2));
        ctx.DrawText(text, font, color, new PointF(x, y));
    }

    private static byte[]? LoadBackgroundBytes(IWebHostEnvironment env)
    {
        foreach (var path in new[]
        {
            System.IO.Path.Combine(env.ContentRootPath, "Seo", "Assets", "og-share-bg.jpg"),
            System.IO.Path.Combine(AppContext.BaseDirectory, "Seo", "Assets", "og-share-bg.jpg")
        })
        {
            if (File.Exists(path))
                return File.ReadAllBytes(path);
        }

        return null;
    }

    private static byte[]? LoadTrophyBytes(IWebHostEnvironment env)
    {
        foreach (var path in new[]
        {
            System.IO.Path.Combine(env.WebRootPath ?? "", "assets", "miliga-ui", "champions", "salon-trophy.webp"),
            System.IO.Path.Combine(env.ContentRootPath, "wwwroot", "assets", "miliga-ui", "champions", "salon-trophy.webp"),
            System.IO.Path.Combine(AppContext.BaseDirectory, "wwwroot", "assets", "miliga-ui", "champions", "salon-trophy.webp")
        })
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                return File.ReadAllBytes(path);
        }

        return null;
    }

    private static FontFamily LoadFamily(IWebHostEnvironment env)
    {
        var collection = new FontCollection();
        var embedded = System.IO.Path.Combine(env.ContentRootPath, "Seo", "Fonts", "Inter-Bold.ttf");
        if (File.Exists(embedded))
            return collection.Add(embedded);

        var output = System.IO.Path.Combine(AppContext.BaseDirectory, "Seo", "Fonts", "Inter-Bold.ttf");
        if (File.Exists(output))
            return collection.Add(output);

        foreach (var name in new[] { "Segoe UI", "Inter", "DejaVu Sans", "Liberation Sans", "Arial", "FreeSans", "Ubuntu" })
        {
            if (SystemFonts.TryGet(name, out var family))
                return family;
        }

        return SystemFonts.Families.First();
    }

    private static string Clip(string? value, int max)
    {
        var t = (value ?? "").Trim();
        if (t.Length <= max) return t;
        return t[..(max - 1)].TrimEnd() + "…";
    }
}
