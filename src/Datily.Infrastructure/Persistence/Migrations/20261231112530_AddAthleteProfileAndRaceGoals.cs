using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Datily.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAthleteProfileAndRaceGoals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "athlete_profile",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    resting_hr = table.Column<int>(type: "integer", nullable: false, defaultValue: 50),
                    max_hr = table.Column<int>(type: "integer", nullable: false, defaultValue: 190),
                    lactate_threshold_hr = table.Column<int>(type: "integer", nullable: true),
                    zone1_floor = table.Column<int>(type: "integer", nullable: true),
                    zone2_floor = table.Column<int>(type: "integer", nullable: true),
                    zone3_floor = table.Column<int>(type: "integer", nullable: true),
                    zone4_floor = table.Column<int>(type: "integer", nullable: true),
                    zone5_floor = table.Column<int>(type: "integer", nullable: true),
                    threshold_pace_sec_per_km = table.Column<double>(type: "double precision", nullable: true),
                    training_method = table.Column<string>(type: "text", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_athlete_profile", x => x.id);
                    table.CheckConstraint("ck_athlete_profile_singleton", "id = 1");
                });

            migrationBuilder.CreateTable(
                name: "race_goals",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    name = table.Column<string>(type: "text", nullable: false),
                    race_date = table.Column<DateOnly>(type: "date", nullable: false),
                    distance_meters = table.Column<double>(type: "double precision", nullable: false),
                    target_time_seconds = table.Column<int>(type: "integer", nullable: false),
                    is_primary = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    status = table.Column<string>(type: "text", nullable: false, defaultValue: "active"),
                    completed_activity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_race_goals", x => x.id);
                    table.CheckConstraint("ck_race_goals_distance_positive", "distance_meters > 0");
                    table.CheckConstraint("ck_race_goals_target_time_positive", "target_time_seconds > 0");
                    table.ForeignKey(
                        name: "FK_race_goals_activities_completed_activity_id",
                        column: x => x.completed_activity_id,
                        principalTable: "activities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.InsertData(
                table: "athlete_profile",
                columns: new[] { "id", "lactate_threshold_hr", "max_hr", "resting_hr", "threshold_pace_sec_per_km", "training_method", "updated_at", "zone1_floor", "zone2_floor", "zone3_floor", "zone4_floor", "zone5_floor" },
                values: new object[] { 1, null, 190, 50, null, null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, null, null });

            migrationBuilder.CreateIndex(
                name: "idx_race_goals_race_date",
                table: "race_goals",
                column: "race_date");

            migrationBuilder.CreateIndex(
                name: "IX_race_goals_completed_activity_id",
                table: "race_goals",
                column: "completed_activity_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "athlete_profile");

            migrationBuilder.DropTable(
                name: "race_goals");
        }
    }
}
