using System;

namespace FootballManager.Application.UseCases.Leagues.UpdateLeague
{
    public class UpdateLeagueRequest
    {
        public Guid LeagueId { get; set; }
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string? Slug { get; set; }
        public string? Description { get; set; }
        public string? LogoUrl { get; set; }
        public string? PrimaryColor { get; set; }
        public string? FontKey { get; set; }
        public string? HeroImageUrl { get; set; }
        public string? TeamHeroImageUrl { get; set; }
        public string? FacebookUrl { get; set; }
        public string? InstagramUrl { get; set; }
        public string? YouTubeUrl { get; set; }
        public string? TikTokUrl { get; set; }
        public bool IsPublic { get; set; }
        public bool IsActive { get; set; }
        public bool HasAnnualFinal { get; set; }
    }
}
