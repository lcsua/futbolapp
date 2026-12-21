using FootballManager.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FootballManager.Infrastructure.Persistence.Configurations
{
    public class LeagueConfiguration : IEntityTypeConfiguration<League>
    {
        public void Configure(EntityTypeBuilder<League> builder)
        {
            builder.ToTable("leagues");

            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).HasColumnName("id");

            builder.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(100)
                .HasColumnName("name");

            builder.HasIndex(e => e.Name).IsUnique();

            builder.Property(e => e.Slug)
                .IsRequired()
                .HasMaxLength(150)
                .HasColumnName("slug");

            builder.HasIndex(e => e.Slug).IsUnique();

            builder.Property(e => e.IsPublic)
                .HasDefaultValue(false)
                .HasColumnName("is_public");

            builder.Property(e => e.HasAnnualFinal)
                .HasDefaultValue(false)
                .HasColumnName("has_annual_final");

            builder.Property(e => e.Description).HasColumnName("description");
            builder.Property(e => e.Country).HasMaxLength(100).HasColumnName("country");
            builder.Property(e => e.LogoUrl).HasColumnName("logo_url");
            builder.Property(e => e.PrimaryColor).HasMaxLength(16).HasColumnName("primary_color");
            builder.Property(e => e.FontKey).HasMaxLength(32).HasColumnName("font_key");
            builder.Property(e => e.HeroImageUrl).HasMaxLength(1000).HasColumnName("hero_image_url");
            builder.Property(e => e.TeamHeroImageUrl).HasMaxLength(1000).HasColumnName("team_hero_image_url");
            builder.Property(e => e.FacebookUrl).HasMaxLength(500).HasColumnName("facebook_url");
            builder.Property(e => e.InstagramUrl).HasMaxLength(500).HasColumnName("instagram_url");
            builder.Property(e => e.YouTubeUrl).HasMaxLength(500).HasColumnName("youtube_url");
            builder.Property(e => e.TikTokUrl).HasMaxLength(500).HasColumnName("tiktok_url");
            builder.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");

            builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            builder.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            builder.Property(e => e.DeletedAt).HasColumnName("deleted_at");

            builder.HasMany(e => e.Seasons)
                .WithOne(e => e.League)
                .HasForeignKey(e => e.LeagueId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
