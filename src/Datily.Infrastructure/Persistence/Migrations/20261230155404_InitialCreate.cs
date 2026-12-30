using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Datily.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pgcrypto", ",,");

            migrationBuilder.CreateTable(
                name: "daily_health",
                columns: table => new
                {
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    resting_hr = table.Column<int>(type: "integer", nullable: true),
                    hrv_avg_ms = table.Column<double>(type: "double precision", nullable: true),
                    hrv_status = table.Column<string>(type: "text", nullable: true),
                    sleep_seconds = table.Column<int>(type: "integer", nullable: true),
                    sleep_deep_seconds = table.Column<int>(type: "integer", nullable: true),
                    sleep_light_seconds = table.Column<int>(type: "integer", nullable: true),
                    sleep_rem_seconds = table.Column<int>(type: "integer", nullable: true),
                    sleep_awake_seconds = table.Column<int>(type: "integer", nullable: true),
                    sleep_score = table.Column<int>(type: "integer", nullable: true),
                    body_battery_max = table.Column<int>(type: "integer", nullable: true),
                    body_battery_min = table.Column<int>(type: "integer", nullable: true),
                    stress_avg = table.Column<int>(type: "integer", nullable: true),
                    steps = table.Column<int>(type: "integer", nullable: true),
                    vo2_max = table.Column<double>(type: "double precision", nullable: true),
                    weight_kg = table.Column<double>(type: "double precision", nullable: true),
                    raw_payload = table.Column<string>(type: "jsonb", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_daily_health", x => x.date);
                });

            migrationBuilder.CreateTable(
                name: "daily_training_load",
                columns: table => new
                {
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    daily_trimp = table.Column<double>(type: "double precision", nullable: false, defaultValue: 0.0),
                    ctl = table.Column<double>(type: "double precision", nullable: false, defaultValue: 0.0),
                    atl = table.Column<double>(type: "double precision", nullable: false, defaultValue: 0.0),
                    tsb = table.Column<double>(type: "double precision", nullable: false, defaultValue: 0.0),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_daily_training_load", x => x.date);
                });

            migrationBuilder.CreateTable(
                name: "garmin_sync_state",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    last_activity_sync = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_health_sync = table.Column<DateOnly>(type: "date", nullable: true),
                    last_sync_status = table.Column<string>(type: "text", nullable: false, defaultValue: "never"),
                    last_error = table.Column<string>(type: "text", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_garmin_sync_state", x => x.id);
                    table.CheckConstraint("ck_garmin_sync_state_singleton", "id = 1");
                });

            migrationBuilder.CreateTable(
                name: "gear",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    name = table.Column<string>(type: "text", nullable: false),
                    brand = table.Column<string>(type: "text", nullable: true),
                    model = table.Column<string>(type: "text", nullable: true),
                    max_distance_km = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false, defaultValue: 700m),
                    initial_distance_km = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false, defaultValue: 0m),
                    is_default = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    retired = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    purchased_at = table.Column<DateOnly>(type: "date", nullable: true),
                    notes = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_gear", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "activities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    garmin_activity_id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    sport_type = table.Column<string>(type: "text", nullable: false, defaultValue: "running"),
                    workout_category = table.Column<string>(type: "text", nullable: true),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    elapsed_seconds = table.Column<int>(type: "integer", nullable: false),
                    moving_seconds = table.Column<int>(type: "integer", nullable: false),
                    distance_meters = table.Column<double>(type: "double precision", nullable: false),
                    elevation_gain_meters = table.Column<double>(type: "double precision", nullable: true),
                    elevation_loss_meters = table.Column<double>(type: "double precision", nullable: true),
                    avg_pace_sec_per_km = table.Column<double>(type: "double precision", nullable: true),
                    gap_sec_per_km = table.Column<double>(type: "double precision", nullable: true),
                    avg_hr = table.Column<int>(type: "integer", nullable: true),
                    max_hr = table.Column<int>(type: "integer", nullable: true),
                    avg_cadence = table.Column<int>(type: "integer", nullable: true),
                    avg_power_watts = table.Column<int>(type: "integer", nullable: true),
                    calories = table.Column<int>(type: "integer", nullable: true),
                    trimp = table.Column<double>(type: "double precision", nullable: true),
                    aerobic_decoupling_pct = table.Column<double>(type: "double precision", nullable: true),
                    perceived_effort = table.Column<short>(type: "smallint", nullable: true),
                    notes = table.Column<string>(type: "text", nullable: true),
                    gear_id = table.Column<Guid>(type: "uuid", nullable: true),
                    fit_storage_path = table.Column<string>(type: "text", nullable: true),
                    start_lat = table.Column<double>(type: "double precision", nullable: true),
                    start_lon = table.Column<double>(type: "double precision", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_activities", x => x.id);
                    table.CheckConstraint("ck_activities_perceived_effort", "perceived_effort BETWEEN 1 AND 10");
                    table.ForeignKey(
                        name: "FK_activities_gear_gear_id",
                        column: x => x.gear_id,
                        principalTable: "gear",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "activity_best_efforts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    activity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    effort_name = table.Column<string>(type: "text", nullable: false),
                    distance_meters = table.Column<double>(type: "double precision", nullable: false),
                    elapsed_seconds = table.Column<double>(type: "double precision", nullable: false),
                    avg_hr = table.Column<int>(type: "integer", nullable: true),
                    achieved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_activity_best_efforts", x => x.id);
                    table.ForeignKey(
                        name: "FK_activity_best_efforts_activities_activity_id",
                        column: x => x.activity_id,
                        principalTable: "activities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "activity_laps",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    activity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lap_index = table.Column<int>(type: "integer", nullable: false),
                    distance_meters = table.Column<double>(type: "double precision", nullable: false),
                    elapsed_seconds = table.Column<double>(type: "double precision", nullable: false),
                    avg_pace_sec_per_km = table.Column<double>(type: "double precision", nullable: true),
                    avg_hr = table.Column<int>(type: "integer", nullable: true),
                    max_hr = table.Column<int>(type: "integer", nullable: true),
                    avg_cadence = table.Column<int>(type: "integer", nullable: true),
                    elevation_gain_meters = table.Column<double>(type: "double precision", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_activity_laps", x => x.id);
                    table.ForeignKey(
                        name: "FK_activity_laps_activities_activity_id",
                        column: x => x.activity_id,
                        principalTable: "activities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "activity_streams",
                columns: table => new
                {
                    activity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sample_count = table.Column<int>(type: "integer", nullable: false),
                    timestamps = table.Column<string>(type: "jsonb", nullable: false),
                    lat = table.Column<string>(type: "jsonb", nullable: true),
                    lon = table.Column<string>(type: "jsonb", nullable: true),
                    altitude = table.Column<string>(type: "jsonb", nullable: true),
                    distance = table.Column<string>(type: "jsonb", nullable: true),
                    speed = table.Column<string>(type: "jsonb", nullable: true),
                    heart_rate = table.Column<string>(type: "jsonb", nullable: true),
                    cadence = table.Column<string>(type: "jsonb", nullable: true),
                    power = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_activity_streams", x => x.activity_id);
                    table.ForeignKey(
                        name: "FK_activity_streams_activities_activity_id",
                        column: x => x.activity_id,
                        principalTable: "activities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ai_insights",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    scope = table.Column<string>(type: "text", nullable: false),
                    activity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    period_start = table.Column<DateOnly>(type: "date", nullable: true),
                    period_end = table.Column<DateOnly>(type: "date", nullable: true),
                    model = table.Column<string>(type: "text", nullable: false),
                    prompt_summary = table.Column<string>(type: "text", nullable: true),
                    content_md = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_insights", x => x.id);
                    table.ForeignKey(
                        name: "FK_ai_insights_activities_activity_id",
                        column: x => x.activity_id,
                        principalTable: "activities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "garmin_sync_state",
                columns: new[] { "id", "last_activity_sync", "last_error", "last_health_sync", "last_sync_status", "updated_at" },
                values: new object[] { 1, null, null, null, "never", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

            migrationBuilder.CreateIndex(
                name: "idx_activities_gear_id",
                table: "activities",
                column: "gear_id");

            migrationBuilder.CreateIndex(
                name: "idx_activities_started_at",
                table: "activities",
                column: "started_at",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_activities_garmin_activity_id",
                table: "activities",
                column: "garmin_activity_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "idx_best_efforts_name_time",
                table: "activity_best_efforts",
                columns: new[] { "effort_name", "elapsed_seconds" });

            migrationBuilder.CreateIndex(
                name: "IX_activity_best_efforts_activity_id_effort_name",
                table: "activity_best_efforts",
                columns: new[] { "activity_id", "effort_name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "idx_activity_laps_activity",
                table: "activity_laps",
                columns: new[] { "activity_id", "lap_index" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "idx_ai_insights_activity",
                table: "ai_insights",
                column: "activity_id");

            migrationBuilder.CreateIndex(
                name: "idx_ai_insights_scope_date",
                table: "ai_insights",
                columns: new[] { "scope", "created_at" },
                descending: new[] { false, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "activity_best_efforts");

            migrationBuilder.DropTable(
                name: "activity_laps");

            migrationBuilder.DropTable(
                name: "activity_streams");

            migrationBuilder.DropTable(
                name: "ai_insights");

            migrationBuilder.DropTable(
                name: "daily_health");

            migrationBuilder.DropTable(
                name: "daily_training_load");

            migrationBuilder.DropTable(
                name: "garmin_sync_state");

            migrationBuilder.DropTable(
                name: "activities");

            migrationBuilder.DropTable(
                name: "gear");
        }
    }
}
