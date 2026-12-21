using System;
using System.Collections.Generic;
using FootballManager.Domain.Common;

namespace FootballManager.Domain.Entities
{
    public class League : Entity
    {
        public string Name { get; private set; }
        public string Slug { get; private set; }
        public string Description { get; private set; }
        public string Country { get; private set; }
        public string LogoUrl { get; private set; }
        public bool IsActive { get; private set; }
        public bool IsPublic { get; private set; }
        /// <summary>When true, the public hall can show the annual final between Apertura and Clausura champions.</summary>
        public bool HasAnnualFinal { get; private set; }

        /// <summary>Custom public accent. Null means the MiLiga green default.</summary>
        public string? PrimaryColor { get; private set; }
        /// <summary>Preset key (barlow, nunito, rubik). Null means Inter.</summary>
        public string? FontKey { get; private set; }
        /// <summary>League home hero background. Null means the product photo.</summary>
        public string? HeroImageUrl { get; private set; }
        /// <summary>Team detail hero background. Null means the product photo.</summary>
        public string? TeamHeroImageUrl { get; private set; }
        public string? FacebookUrl { get; private set; }
        public string? InstagramUrl { get; private set; }
        public string? YouTubeUrl { get; private set; }
        public string? TikTokUrl { get; private set; }

        private readonly List<Season> _seasons = new();
        public virtual IReadOnlyCollection<Season> Seasons => _seasons.AsReadOnly();

        private readonly List<Division> _divisions = new();
        public virtual IReadOnlyCollection<Division> Divisions => _divisions.AsReadOnly();

        private readonly List<Team> _teams = new();
        public virtual IReadOnlyCollection<Team> Teams => _teams.AsReadOnly();

        private readonly List<Club> _clubs = new();
        public virtual IReadOnlyCollection<Club> Clubs => _clubs.AsReadOnly();

        private readonly List<Field> _fields = new();
        public virtual IReadOnlyCollection<Field> Fields => _fields.AsReadOnly();

        private readonly List<UserLeague> _userLeagues = new();
        public virtual IReadOnlyCollection<UserLeague> UserLeagues => _userLeagues.AsReadOnly();

        protected League() { } // For EF Core

        public League(string name, string country, string slug, string description = null, string logoUrl = null, bool isPublic = false, bool isActive = true)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("League name cannot be empty.", nameof(name));
            if (string.IsNullOrWhiteSpace(slug))
                throw new ArgumentException("League slug cannot be empty.", nameof(slug));

            Name = name;
            Country = country;
            Slug = slug.ToLowerInvariant();
            Description = description;
            LogoUrl = logoUrl;
            IsActive = isActive;
            IsPublic = isPublic;
        }

        public void UpdateDetails(string name, string country, string slug, string description, string logoUrl, bool isPublic, bool isActive)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("League name cannot be empty.", nameof(name));
            if (string.IsNullOrWhiteSpace(slug))
                throw new ArgumentException("League slug cannot be empty.", nameof(slug));

            Name = name;
            Country = country;
            Slug = slug.ToLowerInvariant();
            Description = description;
            LogoUrl = logoUrl;
            IsPublic = isPublic;
            IsActive = isActive;
            UpdateTimestamp();
        }

        public void UpdateAppearance(string? primaryColor, string? fontKey, string? heroImageUrl, string? teamHeroImageUrl)
        {
            PrimaryColor = LeagueAppearance.NormalizeColor(primaryColor);
            FontKey = LeagueAppearance.NormalizeFontKey(fontKey);
            HeroImageUrl = LeagueAppearance.NormalizeImageUrl(heroImageUrl);
            TeamHeroImageUrl = LeagueAppearance.NormalizeImageUrl(teamHeroImageUrl);
            UpdateTimestamp();
        }

        public void SetHasAnnualFinal(bool hasAnnualFinal)
        {
            HasAnnualFinal = hasAnnualFinal;
            UpdateTimestamp();
        }

        public void UpdateSocialLinks(string? facebookUrl, string? instagramUrl, string? youTubeUrl, string? tikTokUrl)
        {
            FacebookUrl = NormalizeSocialUrl(facebookUrl, nameof(facebookUrl));
            InstagramUrl = NormalizeSocialUrl(instagramUrl, nameof(instagramUrl));
            YouTubeUrl = NormalizeSocialUrl(youTubeUrl, nameof(youTubeUrl));
            TikTokUrl = NormalizeSocialUrl(tikTokUrl, nameof(tikTokUrl));
            UpdateTimestamp();
        }

        private static string? NormalizeSocialUrl(string? value, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var normalized = value.Trim();
            if (normalized.Length > 500 || !Uri.TryCreate(normalized, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                throw new ArgumentException("Social media links must be valid HTTP or HTTPS URLs.", parameterName);
            return normalized;
        }

        public void Deactivate()
        {
            IsActive = false;
            UpdateTimestamp();
        }

        public void Activate()
        {
            IsActive = true;
            UpdateTimestamp();
        }

        public Season AddSeason(string name, DateOnly startDate, DateOnly? endDate)
        {
            var season = new Season(this, name, startDate, endDate);
            _seasons.Add(season);
            return season;
        }
    }
}
