using System.Text.Json;
using Dapper;
using Datily.Application.Abstractions;
using Datily.Application.Services;
using Datily.Domain.Models;

namespace Datily.Infrastructure.Persistence;

public sealed class PostgresDatilyRepository(
    DbConnectionFactory dbFactory,
    RunningAnalyticsService analytics) : IDatilyRepository
{
    public async Task<HashSet<string>> GetImportedGarminActivityIdsAsync(CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        return (await conn.QueryAsync<string>("SELECT garmin_activity_id FROM activities;")).ToHashSet();
    }

    public async Task<IReadOnlyList<(Guid Id, string GarminActivityId, DateTimeOffset StartedAt)>> GetActivitiesMissingFitStorageAsync(int limit, CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<(Guid Id, string GarminActivityId, DateTime StartedAt)>("""
            SELECT id, garmin_activity_id, started_at
            FROM activities
            WHERE fit_storage_path IS NULL
            ORDER BY started_at DESC
            LIMIT @Limit;
            """, new { Limit = Math.Clamp(limit, 1, 200) });

        return rows
            .Select(r => (r.Id, r.GarminActivityId, new DateTimeOffset(DateTime.SpecifyKind(r.StartedAt, DateTimeKind.Utc))))
            .ToList();
    }

    public async Task UpdateFitStoragePathAsync(Guid activityId, string fitStoragePath, CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        await conn.ExecuteAsync("""
            UPDATE activities
            SET fit_storage_path = @FitStoragePath,
                updated_at = NOW()
            WHERE id = @ActivityId;
            """, new { ActivityId = activityId, FitStoragePath = fitStoragePath });
    }

    public async Task<Guid?> GetDefaultGearIdAsync(CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        return await conn.QueryFirstOrDefaultAsync<Guid?>("SELECT id FROM gear WHERE is_default = TRUE AND retired = FALSE LIMIT 1;");
    }

    public async Task<AthleteHeartRateProfile?> GetAthleteHeartRateProfileAsync(CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        var row = await conn.QueryFirstOrDefaultAsync<(
            int RestingHr,
            int MaxHr,
            int? LactateThresholdHr,
            int? Zone1Floor,
            int? Zone2Floor,
            int? Zone3Floor,
            int? Zone4Floor,
            int? Zone5Floor,
            string? TrainingMethod)>("""
            SELECT resting_hr, max_hr, lactate_threshold_hr,
                   zone1_floor, zone2_floor, zone3_floor, zone4_floor, zone5_floor,
                   training_method
            FROM athlete_profile
            WHERE id = 1;
            """);

        if (row.MaxHr <= row.RestingHr) return null;

        return new AthleteHeartRateProfile(
            row.RestingHr,
            row.MaxHr,
            row.LactateThresholdHr,
            row.Zone1Floor,
            row.Zone2Floor,
            row.Zone3Floor,
            row.Zone4Floor,
            row.Zone5Floor,
            row.TrainingMethod);
    }

    public async Task UpsertAthleteHeartRateProfileAsync(AthleteHeartRateProfile profile, CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        await conn.ExecuteAsync("""
            INSERT INTO athlete_profile (
                id, resting_hr, max_hr, lactate_threshold_hr,
                zone1_floor, zone2_floor, zone3_floor, zone4_floor, zone5_floor,
                training_method, updated_at
            )
            VALUES (
                1, @RestingHr, @MaxHr, @LactateThresholdHr,
                @Zone1Floor, @Zone2Floor, @Zone3Floor, @Zone4Floor, @Zone5Floor,
                @TrainingMethod, NOW()
            )
            ON CONFLICT (id) DO UPDATE SET
                resting_hr = EXCLUDED.resting_hr,
                max_hr = EXCLUDED.max_hr,
                lactate_threshold_hr = COALESCE(EXCLUDED.lactate_threshold_hr, athlete_profile.lactate_threshold_hr),
                zone1_floor = COALESCE(EXCLUDED.zone1_floor, athlete_profile.zone1_floor),
                zone2_floor = COALESCE(EXCLUDED.zone2_floor, athlete_profile.zone2_floor),
                zone3_floor = COALESCE(EXCLUDED.zone3_floor, athlete_profile.zone3_floor),
                zone4_floor = COALESCE(EXCLUDED.zone4_floor, athlete_profile.zone4_floor),
                zone5_floor = COALESCE(EXCLUDED.zone5_floor, athlete_profile.zone5_floor),
                training_method = COALESCE(EXCLUDED.training_method, athlete_profile.training_method),
                updated_at = NOW();
            """, profile);
    }

    public async Task PersistActivityAsync(string garminActivityId, string name, ParsedFitActivity parsed, Guid? gearId, string? fitStoragePath = null, CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var activityId = await conn.ExecuteScalarAsync<Guid>("""
            INSERT INTO activities (
                garmin_activity_id, name, sport_type, started_at,
                elapsed_seconds, moving_seconds, distance_meters,
                elevation_gain_meters, elevation_loss_meters,
                avg_pace_sec_per_km, gap_sec_per_km,
                avg_hr, max_hr, avg_cadence, avg_power_watts, calories,
                trimp, aerobic_decoupling_pct, gear_id, fit_storage_path, start_lat, start_lon
            )
            VALUES (
                @GarminActivityId, @Name, @SportType, @StartedAt,
                @ElapsedSeconds, @MovingSeconds, @DistanceMeters,
                @ElevationGainMeters, @ElevationLossMeters,
                @AvgPaceSecPerKm, @GapSecPerKm,
                @AvgHr, @MaxHr, @AvgCadence, @AvgPowerWatts, @Calories,
                @Trimp, @AerobicDecouplingPct, @GearId, @FitStoragePath, @StartLat, @StartLon
            )
            ON CONFLICT (garmin_activity_id) DO NOTHING
            RETURNING id;
            """, new
        {
            GarminActivityId = garminActivityId,
            Name = name,
            parsed.SportType,
            parsed.StartedAt,
            parsed.ElapsedSeconds,
            parsed.MovingSeconds,
            parsed.DistanceMeters,
            parsed.ElevationGainMeters,
            parsed.ElevationLossMeters,
            parsed.AvgPaceSecPerKm,
            parsed.GapSecPerKm,
            parsed.AvgHr,
            parsed.MaxHr,
            parsed.AvgCadence,
            parsed.AvgPowerWatts,
            parsed.Calories,
            parsed.Trimp,
            parsed.AerobicDecouplingPct,
            GearId = gearId,
            FitStoragePath = fitStoragePath,
            parsed.StartLat,
            parsed.StartLon
        }, transaction: tx);

        if (activityId == Guid.Empty)
        {
            await tx.CommitAsync(ct);
            return;
        }

        await conn.ExecuteAsync("""
            INSERT INTO activity_streams (
                activity_id, sample_count, timestamps, lat, lon, altitude, distance, speed, heart_rate, cadence, power
            )
            VALUES (
                @ActivityId, @SampleCount,
                @Timestamps::jsonb, @Lat::jsonb, @Lon::jsonb, @Altitude::jsonb,
                @Distance::jsonb, @Speed::jsonb, @HeartRate::jsonb, @Cadence::jsonb, @Power::jsonb
            );
            """, new
        {
            ActivityId = activityId,
            parsed.Streams.SampleCount,
            Timestamps = JsonSerializer.Serialize(parsed.Streams.Timestamps),
            Lat = JsonSerializer.Serialize(parsed.Streams.Lat),
            Lon = JsonSerializer.Serialize(parsed.Streams.Lon),
            Altitude = JsonSerializer.Serialize(parsed.Streams.Altitude),
            Distance = JsonSerializer.Serialize(parsed.Streams.Distance),
            Speed = JsonSerializer.Serialize(parsed.Streams.Speed),
            HeartRate = JsonSerializer.Serialize(parsed.Streams.HeartRate),
            Cadence = JsonSerializer.Serialize(parsed.Streams.Cadence),
            Power = JsonSerializer.Serialize(parsed.Streams.Power)
        }, transaction: tx);

        if (parsed.Laps.Count > 0)
        {
            await conn.ExecuteAsync("""
                INSERT INTO activity_laps (
                    activity_id, lap_index, distance_meters, elapsed_seconds,
                    avg_pace_sec_per_km, avg_hr, max_hr, avg_cadence, elevation_gain_meters
                )
                VALUES (
                    @ActivityId, @LapIndex, @DistanceMeters, @ElapsedSeconds,
                    @AvgPaceSecPerKm, @AvgHr, @MaxHr, @AvgCadence, @ElevationGainMeters
                );
                """, parsed.Laps.Select(l => new
            {
                ActivityId = activityId,
                l.LapIndex,
                l.DistanceMeters,
                l.ElapsedSeconds,
                l.AvgPaceSecPerKm,
                l.AvgHr,
                l.MaxHr,
                l.AvgCadence,
                l.ElevationGainMeters
            }), transaction: tx);
        }

        if (parsed.BestEfforts.Count > 0)
        {
            await conn.ExecuteAsync("""
                INSERT INTO activity_best_efforts (
                    activity_id, effort_name, distance_meters, elapsed_seconds, avg_hr, achieved_at
                )
                VALUES (
                    @ActivityId, @EffortName, @DistanceMeters, @ElapsedSeconds, @AvgHr, @AchievedAt
                );
                """, parsed.BestEfforts.Select(be => new
            {
                ActivityId = activityId,
                be.EffortName,
                be.DistanceMeters,
                be.ElapsedSeconds,
                be.AvgHr,
                be.AchievedAt
            }), transaction: tx);
        }

        await tx.CommitAsync(ct);
    }

    public async Task UpsertDailyHealthAsync(DailyHealth health, string? rawPayloadJson, CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);

        await conn.ExecuteAsync("""
            INSERT INTO daily_health (
                date, resting_hr, hrv_avg_ms, hrv_status,
                sleep_seconds, sleep_deep_seconds, sleep_light_seconds, sleep_rem_seconds, sleep_awake_seconds, sleep_score,
                body_battery_max, body_battery_min, stress_avg, steps, vo2_max, weight_kg, raw_payload, updated_at
            )
            VALUES (
                @Date, @RestingHr, @HrvAvgMs, @HrvStatus,
                @SleepSeconds, @SleepDeepSeconds, @SleepLightSeconds, @SleepRemSeconds, @SleepAwakeSeconds, @SleepScore,
                @BodyBatteryMax, @BodyBatteryMin, @StressAvg, @Steps, @Vo2Max, @WeightKg, @Raw::jsonb, NOW()
            )
            ON CONFLICT (date) DO UPDATE SET
                resting_hr = COALESCE(EXCLUDED.resting_hr, daily_health.resting_hr),
                hrv_avg_ms = COALESCE(EXCLUDED.hrv_avg_ms, daily_health.hrv_avg_ms),
                hrv_status = COALESCE(EXCLUDED.hrv_status, daily_health.hrv_status),
                sleep_seconds = COALESCE(EXCLUDED.sleep_seconds, daily_health.sleep_seconds),
                sleep_deep_seconds = COALESCE(EXCLUDED.sleep_deep_seconds, daily_health.sleep_deep_seconds),
                sleep_light_seconds = COALESCE(EXCLUDED.sleep_light_seconds, daily_health.sleep_light_seconds),
                sleep_rem_seconds = COALESCE(EXCLUDED.sleep_rem_seconds, daily_health.sleep_rem_seconds),
                sleep_awake_seconds = COALESCE(EXCLUDED.sleep_awake_seconds, daily_health.sleep_awake_seconds),
                sleep_score = COALESCE(EXCLUDED.sleep_score, daily_health.sleep_score),
                body_battery_max = COALESCE(EXCLUDED.body_battery_max, daily_health.body_battery_max),
                body_battery_min = COALESCE(EXCLUDED.body_battery_min, daily_health.body_battery_min),
                stress_avg = COALESCE(EXCLUDED.stress_avg, daily_health.stress_avg),
                steps = COALESCE(EXCLUDED.steps, daily_health.steps),
                vo2_max = COALESCE(EXCLUDED.vo2_max, daily_health.vo2_max),
                weight_kg = COALESCE(EXCLUDED.weight_kg, daily_health.weight_kg),
                raw_payload = COALESCE(EXCLUDED.raw_payload, daily_health.raw_payload),
                updated_at = NOW();
            """, new
        {
            Date = health.Date.ToDateTime(TimeOnly.MinValue),
            health.RestingHr,
            health.HrvAvgMs,
            health.HrvStatus,
            health.SleepSeconds,
            health.SleepDeepSeconds,
            health.SleepLightSeconds,
            health.SleepRemSeconds,
            health.SleepAwakeSeconds,
            health.SleepScore,
            health.BodyBatteryMax,
            health.BodyBatteryMin,
            health.StressAvg,
            health.Steps,
            health.Vo2Max,
            health.WeightKg,
            Raw = rawPayloadJson
        });
    }

    public async Task<int> RecalculateTrainingLoadAsync(CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);

        var rows = (await conn.QueryAsync<(DateOnly Day, double TotalTrimp)>("""
            SELECT DATE(started_at AT TIME ZONE 'UTC') AS day,
                   COALESCE(SUM(trimp), 0) AS total_trimp
            FROM activities
            WHERE trimp IS NOT NULL
            GROUP BY DATE(started_at AT TIME ZONE 'UTC')
            ORDER BY day ASC;
            """)).ToList();

        if (rows.Count == 0) return 0;

        var trimpByDay = rows.ToDictionary(r => r.Day, r => r.TotalTrimp);
        var startDay = rows.First().Day;
        var endDay = DateOnly.FromDateTime(DateTime.UtcNow);

        var series = analytics.ComputeTrainingLoadSeries(trimpByDay, startDay, endDay);
        if (series.Count == 0) return 0;

        // Bulk upsert in one round-trip using PostgreSQL UNNEST instead of one statement per day.
        await conn.ExecuteAsync("""
            INSERT INTO daily_training_load (date, daily_trimp, ctl, atl, tsb, updated_at)
            SELECT d, t, c, a, b, NOW()
            FROM UNNEST(@Dates, @DailyTrimps, @Ctls, @Atls, @Tsbs) AS u(d, t, c, a, b)
            ON CONFLICT (date) DO UPDATE SET
                daily_trimp = EXCLUDED.daily_trimp,
                ctl = EXCLUDED.ctl,
                atl = EXCLUDED.atl,
                tsb = EXCLUDED.tsb,
                updated_at = NOW();
            """, new
        {
            Dates = series.Select(s => s.Date.ToDateTime(TimeOnly.MinValue)).ToArray(),
            DailyTrimps = series.Select(s => s.DailyTrimp).ToArray(),
            Ctls = series.Select(s => s.Ctl).ToArray(),
            Atls = series.Select(s => s.Atl).ToArray(),
            Tsbs = series.Select(s => s.Tsb).ToArray()
        });

        return series.Count;
    }

    public async Task RecordSyncSuccessAsync(CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        await conn.ExecuteAsync("""
            UPDATE garmin_sync_state
            SET last_activity_sync = NOW(),
                last_health_sync = CURRENT_DATE,
                last_sync_status = 'ok',
                last_error = NULL,
                updated_at = NOW()
            WHERE id = 1;
            """);
    }

    public async Task RecordSyncErrorAsync(string error, CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        await conn.ExecuteAsync("""
            UPDATE garmin_sync_state
            SET last_sync_status = 'error',
                last_error = @Error,
                updated_at = NOW()
            WHERE id = 1;
            """, new { Error = error });
    }

    public async Task<IReadOnlyList<ActivitySummary>> GetActivitiesAsync(int limit, int offset, CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        return (await conn.QueryAsync<ActivitySummary>("""
            SELECT id, garmin_activity_id, name, sport_type, workout_category,
                   started_at, elapsed_seconds, moving_seconds, distance_meters,
                   elevation_gain_meters, elevation_loss_meters,
                   avg_pace_sec_per_km, gap_sec_per_km,
                   avg_hr, max_hr, avg_cadence, avg_power_watts, calories,
                   trimp, aerobic_decoupling_pct, perceived_effort, notes,
                   gear_id, start_lat, start_lon
            FROM activities
            ORDER BY started_at DESC
            LIMIT @Limit OFFSET @Offset;
            """, new { Limit = Math.Clamp(limit, 1, 200), Offset = Math.Max(0, offset) })).ToList();
    }

    public async Task<(ActivitySummary Activity, IReadOnlyList<ActivityLap> Laps, IReadOnlyList<ActivityBestEffort> BestEfforts)?> GetActivityDetailAsync(Guid id, CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        var activity = await conn.QueryFirstOrDefaultAsync<ActivitySummary>("""
            SELECT id, garmin_activity_id, name, sport_type, workout_category,
                   started_at, elapsed_seconds, moving_seconds, distance_meters,
                   elevation_gain_meters, elevation_loss_meters,
                   avg_pace_sec_per_km, gap_sec_per_km,
                   avg_hr, max_hr, avg_cadence, avg_power_watts, calories,
                   trimp, aerobic_decoupling_pct, perceived_effort, notes,
                   gear_id, start_lat, start_lon
            FROM activities
            WHERE id = @Id;
            """, new { Id = id });

        if (activity is null) return null;

        var laps = (await conn.QueryAsync<ActivityLap>("""
            SELECT lap_index, distance_meters, elapsed_seconds, avg_pace_sec_per_km,
                   avg_hr, max_hr, avg_cadence, elevation_gain_meters
            FROM activity_laps
            WHERE activity_id = @Id
            ORDER BY lap_index ASC;
            """, new { Id = id })).ToList();

        var bestEfforts = (await conn.QueryAsync<ActivityBestEffort>("""
            SELECT effort_name, distance_meters, elapsed_seconds, avg_hr, achieved_at
            FROM activity_best_efforts
            WHERE activity_id = @Id
            ORDER BY distance_meters ASC;
            """, new { Id = id })).ToList();

        return (activity, laps, bestEfforts);
    }

    public async Task<object?> GetActivityStreamsRawAsync(Guid id, CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        return await conn.QueryFirstOrDefaultAsync("""
            SELECT sample_count, timestamps::text AS timestamps, lat::text AS lat, lon::text AS lon,
                   altitude::text AS altitude, distance::text AS distance, speed::text AS speed,
                   heart_rate::text AS heart_rate, cadence::text AS cadence, power::text AS power
            FROM activity_streams
            WHERE activity_id = @Id;
            """, new { Id = id });
    }

    public async Task<IReadOnlyList<object>> GetTrainingLoadAsync(int days, CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        return (await conn.QueryAsync("""
            SELECT date, daily_trimp, ctl, atl, tsb
            FROM daily_training_load
            WHERE date >= CURRENT_DATE - @Days
            ORDER BY date ASC;
            """, new { Days = Math.Clamp(days, 7, 730) })).ToList();
    }

    public async Task<IReadOnlyList<object>> GetDailyHealthAsync(int days, CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        return (await conn.QueryAsync("""
            SELECT date, resting_hr, hrv_avg_ms, hrv_status,
                   sleep_seconds, sleep_deep_seconds, sleep_light_seconds, sleep_rem_seconds, sleep_awake_seconds, sleep_score,
                   body_battery_max, body_battery_min, stress_avg, steps, vo2_max, weight_kg
            FROM daily_health
            WHERE date >= CURRENT_DATE - @Days
            ORDER BY date DESC;
            """, new { Days = Math.Clamp(days, 1, 365) })).ToList();
    }

    public async Task<IReadOnlyList<object>> GetGearAsync(CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        return (await conn.QueryAsync("""
            SELECT g.id, g.name, g.brand, g.model, g.max_distance_km, g.initial_distance_km,
                   (g.initial_distance_km + COALESCE(SUM(a.distance_meters) / 1000.0, 0)) AS total_distance_km,
                   g.is_default, g.retired, g.purchased_at, g.notes
            FROM gear g
            LEFT JOIN activities a ON a.gear_id = g.id
            GROUP BY g.id
            ORDER BY g.retired ASC, g.is_default DESC, g.created_at DESC;
            """)).ToList();
    }

    public async Task<Guid> CreateGearAsync(CreateGearCommand command, CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<Guid>("""
            INSERT INTO gear (name, brand, model, max_distance_km, initial_distance_km, is_default, purchased_at, notes)
            VALUES (@Name, @Brand, @Model, @MaxDistanceKm, @InitialDistanceKm, @IsDefault, @PurchasedAt, @Notes)
            RETURNING id;
            """, new
        {
            command.Name,
            command.Brand,
            command.Model,
            command.MaxDistanceKm,
            command.InitialDistanceKm,
            command.IsDefault,
            PurchasedAt = command.PurchasedAt?.ToDateTime(TimeOnly.MinValue),
            command.Notes
        });
    }

    public async Task<IReadOnlyList<ActivityBestEffort>> GetRecentBestEffortsAsync(int days, CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        return (await conn.QueryAsync<ActivityBestEffort>("""
            SELECT effort_name, distance_meters, elapsed_seconds, avg_hr, achieved_at
            FROM activity_best_efforts
            WHERE achieved_at >= NOW() - (@Days * INTERVAL '1 day')
            ORDER BY distance_meters ASC, elapsed_seconds ASC;
            """, new { Days = Math.Clamp(days, 7, 730) })).ToList();
    }

    public async Task<IReadOnlyList<RaceGoalSummary>> GetRaceGoalsAsync(CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        return (await conn.QueryAsync<RaceGoalSummary>("""
            SELECT id, name, race_date, distance_meters, target_time_seconds,
                   is_primary, status, completed_activity_id, notes, created_at, updated_at
            FROM race_goals
            ORDER BY is_primary DESC,
                     CASE status WHEN 'active' THEN 0 WHEN 'completed' THEN 1 ELSE 2 END ASC,
                     race_date ASC;
            """)).ToList();
    }

    public async Task<Guid> CreateRaceGoalAsync(CreateRaceGoalCommand command, CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        if (command.IsPrimary)
        {
            await conn.ExecuteAsync(
                "UPDATE race_goals SET is_primary = FALSE, updated_at = NOW() WHERE is_primary = TRUE;",
                transaction: tx);
        }

        var id = await conn.ExecuteScalarAsync<Guid>("""
            INSERT INTO race_goals (name, race_date, distance_meters, target_time_seconds, is_primary, notes)
            VALUES (@Name, @RaceDate, @DistanceMeters, @TargetTimeSeconds, @IsPrimary, @Notes)
            RETURNING id;
            """, new
        {
            command.Name,
            RaceDate = command.RaceDate.ToDateTime(TimeOnly.MinValue),
            command.DistanceMeters,
            command.TargetTimeSeconds,
            command.IsPrimary,
            command.Notes
        }, transaction: tx);

        await tx.CommitAsync(ct);
        return id;
    }

    public async Task<bool> UpdateRaceGoalAsync(Guid id, UpdateRaceGoalCommand command, CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        if (command.IsPrimary)
        {
            await conn.ExecuteAsync(
                "UPDATE race_goals SET is_primary = FALSE, updated_at = NOW() WHERE is_primary = TRUE AND id <> @Id;",
                new { Id = id },
                transaction: tx);
        }

        var rows = await conn.ExecuteAsync("""
            UPDATE race_goals
            SET name = @Name,
                race_date = @RaceDate,
                distance_meters = @DistanceMeters,
                target_time_seconds = @TargetTimeSeconds,
                is_primary = @IsPrimary,
                status = @Status,
                completed_activity_id = @CompletedActivityId,
                notes = @Notes,
                updated_at = NOW()
            WHERE id = @Id;
            """, new
        {
            Id = id,
            command.Name,
            RaceDate = command.RaceDate.ToDateTime(TimeOnly.MinValue),
            command.DistanceMeters,
            command.TargetTimeSeconds,
            command.IsPrimary,
            command.Status,
            command.CompletedActivityId,
            command.Notes
        }, transaction: tx);

        await tx.CommitAsync(ct);
        return rows > 0;
    }

    public async Task<bool> DeleteRaceGoalAsync(Guid id, CancellationToken ct = default)
    {
        await using var conn = await dbFactory.OpenConnectionAsync(ct);
        var rows = await conn.ExecuteAsync("DELETE FROM race_goals WHERE id = @Id;", new { Id = id });
        return rows > 0;
    }
}
