using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FootballManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LeagueAnnualFinals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "has_annual_final",
                table: "leagues",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "league_annual_finals",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    league_id = table.Column<Guid>(type: "uuid", nullable: false),
                    year = table.Column<int>(type: "integer", nullable: false),
                    division_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    division_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    division_id = table.Column<Guid>(type: "uuid", nullable: true),
                    apertura_team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    clausura_team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    home_team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    away_team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    match_date = table.Column<DateOnly>(type: "date", nullable: true),
                    start_time = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    field_id = table.Column<Guid>(type: "uuid", nullable: true),
                    home_goals = table.Column<int>(type: "integer", nullable: true),
                    away_goals = table.Column<int>(type: "integer", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_league_annual_finals", x => x.id);
                    table.CheckConstraint("CK_league_annual_finals_scores", "(home_goals IS NULL AND away_goals IS NULL) OR (home_goals IS NOT NULL AND away_goals IS NOT NULL AND home_goals >= 0 AND away_goals >= 0)");
                    table.CheckConstraint("CK_league_annual_finals_year", "year >= 1900 AND year <= 2100");
                    table.ForeignKey(
                        name: "FK_league_annual_finals_fields_field_id",
                        column: x => x.field_id,
                        principalTable: "fields",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_league_annual_finals_leagues_league_id",
                        column: x => x.league_id,
                        principalTable: "leagues",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_league_annual_finals_field_id",
                table: "league_annual_finals",
                column: "field_id");

            migrationBuilder.CreateIndex(
                name: "UX_league_annual_finals_division",
                table: "league_annual_finals",
                columns: new[] { "league_id", "year", "division_key" },
                unique: true,
                filter: "deleted_at IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "league_annual_finals");

            migrationBuilder.DropColumn(
                name: "has_annual_final",
                table: "leagues");
        }
    }
}
