using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FootballManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LeagueAnnualFinalPenalties : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "away_penalties",
                table: "league_annual_finals",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "home_penalties",
                table: "league_annual_finals",
                type: "integer",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_league_annual_finals_penalties",
                table: "league_annual_finals",
                sql: "(home_penalties IS NULL AND away_penalties IS NULL) OR (home_penalties IS NOT NULL AND away_penalties IS NOT NULL AND home_penalties >= 0 AND away_penalties >= 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_league_annual_finals_penalties",
                table: "league_annual_finals");

            migrationBuilder.DropColumn(
                name: "away_penalties",
                table: "league_annual_finals");

            migrationBuilder.DropColumn(
                name: "home_penalties",
                table: "league_annual_finals");
        }
    }
}
