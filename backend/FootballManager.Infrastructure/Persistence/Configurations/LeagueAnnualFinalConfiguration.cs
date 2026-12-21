using FootballManager.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FootballManager.Infrastructure.Persistence.Configurations
{
    public class LeagueAnnualFinalConfiguration : IEntityTypeConfiguration<LeagueAnnualFinal>
    {
        public void Configure(EntityTypeBuilder<LeagueAnnualFinal> builder)
        {
            builder.ToTable("league_annual_finals", t =>
            {
                t.HasCheckConstraint("CK_league_annual_finals_year", "year >= 1900 AND year <= 2100");
                t.HasCheckConstraint(
                    "CK_league_annual_finals_scores",
                    "(home_goals IS NULL AND away_goals IS NULL) OR (home_goals IS NOT NULL AND away_goals IS NOT NULL AND home_goals >= 0 AND away_goals >= 0)");
                t.HasCheckConstraint(
                    "CK_league_annual_finals_penalties",
                    "(home_penalties IS NULL AND away_penalties IS NULL) OR (home_penalties IS NOT NULL AND away_penalties IS NOT NULL AND home_penalties >= 0 AND away_penalties >= 0)");
            });

            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).HasColumnName("id");
            builder.Property(e => e.LeagueId).HasColumnName("league_id");
            builder.Property(e => e.Year).HasColumnName("year");
            builder.Property(e => e.DivisionName).IsRequired().HasMaxLength(120).HasColumnName("division_name");
            builder.Property(e => e.DivisionKey).IsRequired().HasMaxLength(120).HasColumnName("division_key");
            builder.Property(e => e.DivisionId).HasColumnName("division_id");
            builder.Property(e => e.AperturaTeamId).HasColumnName("apertura_team_id");
            builder.Property(e => e.ClausuraTeamId).HasColumnName("clausura_team_id");
            builder.Property(e => e.HomeTeamId).HasColumnName("home_team_id");
            builder.Property(e => e.AwayTeamId).HasColumnName("away_team_id");
            builder.Property(e => e.MatchDate).HasColumnName("match_date").HasColumnType("date");
            builder.Property(e => e.StartTime).HasColumnName("start_time");
            builder.Property(e => e.FieldId).HasColumnName("field_id");
            builder.Property(e => e.HomeGoals).HasColumnName("home_goals");
            builder.Property(e => e.AwayGoals).HasColumnName("away_goals");
            builder.Property(e => e.HomePenalties).HasColumnName("home_penalties");
            builder.Property(e => e.AwayPenalties).HasColumnName("away_penalties");
            builder.Property(e => e.CreatedAt).HasColumnName("created_at");
            builder.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            builder.Property(e => e.DeletedAt).HasColumnName("deleted_at");

            builder.HasIndex(e => new { e.LeagueId, e.Year, e.DivisionKey })
                .IsUnique()
                .HasFilter("deleted_at IS NULL")
                .HasDatabaseName("UX_league_annual_finals_division");

            builder.HasOne(e => e.League)
                .WithMany()
                .HasForeignKey(e => e.LeagueId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(e => e.Field)
                .WithMany()
                .HasForeignKey(e => e.FieldId)
                .OnDelete(DeleteBehavior.SetNull);
        }
    }
}
