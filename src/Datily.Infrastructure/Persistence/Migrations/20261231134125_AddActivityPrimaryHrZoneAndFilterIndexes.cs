using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Datily.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddActivityPrimaryHrZoneAndFilterIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "idx_activities_started_at",
                table: "activities");

            migrationBuilder.AddColumn<short>(
                name: "primary_hr_zone",
                table: "activities",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "primary_hr_zone_pct",
                table: "activities",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "primary_hr_zone_seconds",
                table: "activities",
                type: "integer",
                nullable: true);

            // Backfill dominant HR zone metrics for existing activities from stored heart_rate streams.
            migrationBuilder.Sql("""
                WITH profile AS (
                    SELECT
                        COALESCE(zone2_floor, 125) AS z2,
                        COALESCE(zone3_floor, 145) AS z3,
                        COALESCE(zone4_floor, 165) AS z4,
                        COALESCE(zone5_floor, 180) AS z5
                    FROM athlete_profile
                    WHERE id = 1
                    UNION ALL
                    SELECT 125, 145, 165, 180
                    LIMIT 1
                ),
                samples AS (
                    SELECT
                        s.activity_id,
                        ts.ord,
                        (ts.val)::int AS ts_val,
                        LAG((ts.val)::int) OVER (PARTITION BY s.activity_id ORDER BY ts.ord) AS prev_ts,
                        NULLIF(hr.val, 'null')::int AS hr_val
                    FROM activity_streams s
                    CROSS JOIN LATERAL jsonb_array_elements_text(s.timestamps) WITH ORDINALITY AS ts(val, ord)
                    JOIN LATERAL jsonb_array_elements_text(s.heart_rate) WITH ORDINALITY AS hr(val, ord)
                        ON hr.ord = ts.ord
                    WHERE s.heart_rate IS NOT NULL
                      AND jsonb_typeof(s.heart_rate) = 'array'
                      AND jsonb_array_length(s.heart_rate) > 1
                ),
                zone_totals AS (
                    SELECT
                        sa.activity_id,
                        CASE
                            WHEN sa.hr_val >= p.z5 THEN 5
                            WHEN sa.hr_val >= p.z4 THEN 4
                            WHEN sa.hr_val >= p.z3 THEN 3
                            WHEN sa.hr_val >= p.z2 THEN 2
                            ELSE 1
                        END AS zone_num,
                        SUM(LEAST(15, GREATEST(0, sa.ts_val - sa.prev_ts))) AS zone_secs
                    FROM samples sa
                    CROSS JOIN profile p
                    WHERE sa.prev_ts IS NOT NULL
                      AND sa.hr_val IS NOT NULL
                      AND sa.hr_val > 0
                      AND (sa.ts_val - sa.prev_ts) > 0
                    GROUP BY sa.activity_id, zone_num
                ),
                ranked AS (
                    SELECT
                        activity_id,
                        zone_num,
                        zone_secs,
                        SUM(zone_secs) OVER (PARTITION BY activity_id) AS total_secs,
                        ROW_NUMBER() OVER (PARTITION BY activity_id ORDER BY zone_secs DESC, zone_num ASC) AS rn
                    FROM zone_totals
                )
                UPDATE activities a
                SET primary_hr_zone = r.zone_num::smallint,
                    primary_hr_zone_seconds = r.zone_secs::int,
                    primary_hr_zone_pct = ROUND((r.zone_secs::numeric / r.total_secs::numeric) * 100.0, 1)::double precision
                FROM ranked r
                WHERE a.id = r.activity_id
                  AND r.rn = 1
                  AND r.total_secs > 0;
                """);

            migrationBuilder.CreateIndex(
                name: "idx_activities_avg_hr",
                table: "activities",
                column: "avg_hr");

            migrationBuilder.CreateIndex(
                name: "idx_activities_avg_pace_sec_per_km",
                table: "activities",
                column: "avg_pace_sec_per_km");

            migrationBuilder.CreateIndex(
                name: "idx_activities_distance_meters",
                table: "activities",
                column: "distance_meters");

            migrationBuilder.CreateIndex(
                name: "idx_activities_elevation_gain_meters",
                table: "activities",
                column: "elevation_gain_meters");

            migrationBuilder.CreateIndex(
                name: "idx_activities_primary_hr_zone_started_at",
                table: "activities",
                columns: new[] { "primary_hr_zone", "started_at", "id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "idx_activities_sport_type_started_at",
                table: "activities",
                columns: new[] { "sport_type", "started_at", "id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "idx_activities_started_at_id",
                table: "activities",
                columns: new[] { "started_at", "id" },
                descending: new bool[0]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "idx_activities_avg_hr",
                table: "activities");

            migrationBuilder.DropIndex(
                name: "idx_activities_avg_pace_sec_per_km",
                table: "activities");

            migrationBuilder.DropIndex(
                name: "idx_activities_distance_meters",
                table: "activities");

            migrationBuilder.DropIndex(
                name: "idx_activities_elevation_gain_meters",
                table: "activities");

            migrationBuilder.DropIndex(
                name: "idx_activities_primary_hr_zone_started_at",
                table: "activities");

            migrationBuilder.DropIndex(
                name: "idx_activities_sport_type_started_at",
                table: "activities");

            migrationBuilder.DropIndex(
                name: "idx_activities_started_at_id",
                table: "activities");

            migrationBuilder.DropColumn(
                name: "primary_hr_zone",
                table: "activities");

            migrationBuilder.DropColumn(
                name: "primary_hr_zone_pct",
                table: "activities");

            migrationBuilder.DropColumn(
                name: "primary_hr_zone_seconds",
                table: "activities");

            migrationBuilder.CreateIndex(
                name: "idx_activities_started_at",
                table: "activities",
                column: "started_at",
                descending: new bool[0]);
        }
    }
}
