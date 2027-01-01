using Datily.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Datily.Infrastructure.Persistence.Configurations;

internal sealed class GarminSyncStateConfiguration : IEntityTypeConfiguration<GarminSyncState>
{
    public void Configure(EntityTypeBuilder<GarminSyncState> builder)
    {
        builder.ToTable("garmin_sync_state", t =>
            t.HasCheckConstraint("ck_garmin_sync_state_singleton", "id = 1"));

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever()
            .HasDefaultValue(1);

        builder.Property(x => x.LastActivitySync).HasColumnName("last_activity_sync");
        builder.Property(x => x.LastHealthSync).HasColumnName("last_health_sync");
        builder.Property(x => x.LastSyncStatus)
            .HasColumnName("last_sync_status")
            .IsRequired()
            .HasDefaultValue("never");
        builder.Property(x => x.LastError).HasColumnName("last_error");
        builder.Property(x => x.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("NOW()");

        builder.HasData(new GarminSyncState
        {
            Id = 1,
            LastSyncStatus = "never",
            UpdatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
        });
    }
}

internal sealed class GearConfiguration : IEntityTypeConfiguration<Gear>
{
    public void Configure(EntityTypeBuilder<Gear> builder)
    {
        builder.ToTable("gear");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(x => x.Name).HasColumnName("name").IsRequired();
        builder.Property(x => x.Brand).HasColumnName("brand");
        builder.Property(x => x.Model).HasColumnName("model");
        builder.Property(x => x.MaxDistanceKm)
            .HasColumnName("max_distance_km")
            .HasPrecision(7, 2)
            .HasDefaultValue(700m);
        builder.Property(x => x.InitialDistanceKm)
            .HasColumnName("initial_distance_km")
            .HasPrecision(7, 2)
            .HasDefaultValue(0m);
        builder.Property(x => x.IsDefault)
            .HasColumnName("is_default")
            .HasDefaultValue(false);
        builder.Property(x => x.Retired)
            .HasColumnName("retired")
            .HasDefaultValue(false);
        builder.Property(x => x.PurchasedAt).HasColumnName("purchased_at");
        builder.Property(x => x.Notes).HasColumnName("notes");
        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("NOW()");
    }
}

internal sealed class ActivityConfiguration : IEntityTypeConfiguration<Activity>
{
    public void Configure(EntityTypeBuilder<Activity> builder)
    {
        builder.ToTable("activities", t =>
            t.HasCheckConstraint("ck_activities_perceived_effort", "perceived_effort BETWEEN 1 AND 10"));

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(x => x.GarminActivityId).HasColumnName("garmin_activity_id").IsRequired();
        builder.Property(x => x.Name).HasColumnName("name").IsRequired();
        builder.Property(x => x.SportType)
            .HasColumnName("sport_type")
            .IsRequired()
            .HasDefaultValue("running");
        builder.Property(x => x.WorkoutCategory).HasColumnName("workout_category");
        builder.Property(x => x.StartedAt).HasColumnName("started_at");
        builder.Property(x => x.ElapsedSeconds).HasColumnName("elapsed_seconds");
        builder.Property(x => x.MovingSeconds).HasColumnName("moving_seconds");
        builder.Property(x => x.DistanceMeters).HasColumnName("distance_meters");
        builder.Property(x => x.ElevationGainMeters).HasColumnName("elevation_gain_meters");
        builder.Property(x => x.ElevationLossMeters).HasColumnName("elevation_loss_meters");
        builder.Property(x => x.AvgPaceSecPerKm).HasColumnName("avg_pace_sec_per_km");
        builder.Property(x => x.GapSecPerKm).HasColumnName("gap_sec_per_km");
        builder.Property(x => x.AvgHr).HasColumnName("avg_hr");
        builder.Property(x => x.MaxHr).HasColumnName("max_hr");
        builder.Property(x => x.AvgCadence).HasColumnName("avg_cadence");
        builder.Property(x => x.AvgPowerWatts).HasColumnName("avg_power_watts");
        builder.Property(x => x.Calories).HasColumnName("calories");
        builder.Property(x => x.Trimp).HasColumnName("trimp");
        builder.Property(x => x.AerobicDecouplingPct).HasColumnName("aerobic_decoupling_pct");
        builder.Property(x => x.PrimaryHrZone).HasColumnName("primary_hr_zone");
        builder.Property(x => x.PrimaryHrZoneSeconds).HasColumnName("primary_hr_zone_seconds");
        builder.Property(x => x.PrimaryHrZonePct).HasColumnName("primary_hr_zone_pct");
        builder.Property(x => x.PerceivedEffort).HasColumnName("perceived_effort");
        builder.Property(x => x.Notes).HasColumnName("notes");
        builder.Property(x => x.GearId).HasColumnName("gear_id");
        builder.Property(x => x.FitStoragePath).HasColumnName("fit_storage_path");
        builder.Property(x => x.StartLat).HasColumnName("start_lat");
        builder.Property(x => x.StartLon).HasColumnName("start_lon");
        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("NOW()");
        builder.Property(x => x.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("NOW()");

        builder.HasIndex(x => x.GarminActivityId).IsUnique();
        builder.HasIndex(x => new { x.StartedAt, x.Id })
            .HasDatabaseName("idx_activities_started_at_id")
            .IsDescending(true, true);
        builder.HasIndex(x => new { x.SportType, x.StartedAt, x.Id })
            .HasDatabaseName("idx_activities_sport_type_started_at")
            .IsDescending(false, true, true);
        builder.HasIndex(x => new { x.PrimaryHrZone, x.StartedAt, x.Id })
            .HasDatabaseName("idx_activities_primary_hr_zone_started_at")
            .IsDescending(false, true, true);
        builder.HasIndex(x => x.DistanceMeters)
            .HasDatabaseName("idx_activities_distance_meters");
        builder.HasIndex(x => x.AvgHr)
            .HasDatabaseName("idx_activities_avg_hr");
        builder.HasIndex(x => x.AvgPaceSecPerKm)
            .HasDatabaseName("idx_activities_avg_pace_sec_per_km");
        builder.HasIndex(x => x.ElevationGainMeters)
            .HasDatabaseName("idx_activities_elevation_gain_meters");
        builder.HasIndex(x => x.GearId)
            .HasDatabaseName("idx_activities_gear_id");

        builder.HasOne(x => x.Gear)
            .WithMany(g => g.Activities)
            .HasForeignKey(x => x.GearId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class ActivityStreamConfiguration : IEntityTypeConfiguration<ActivityStream>
{
    public void Configure(EntityTypeBuilder<ActivityStream> builder)
    {
        builder.ToTable("activity_streams");

        builder.HasKey(x => x.ActivityId);
        builder.Property(x => x.ActivityId).HasColumnName("activity_id");
        builder.Property(x => x.SampleCount).HasColumnName("sample_count");
        builder.Property(x => x.Timestamps).HasColumnName("timestamps").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.Lat).HasColumnName("lat").HasColumnType("jsonb");
        builder.Property(x => x.Lon).HasColumnName("lon").HasColumnType("jsonb");
        builder.Property(x => x.Altitude).HasColumnName("altitude").HasColumnType("jsonb");
        builder.Property(x => x.Distance).HasColumnName("distance").HasColumnType("jsonb");
        builder.Property(x => x.Speed).HasColumnName("speed").HasColumnType("jsonb");
        builder.Property(x => x.HeartRate).HasColumnName("heart_rate").HasColumnType("jsonb");
        builder.Property(x => x.Cadence).HasColumnName("cadence").HasColumnType("jsonb");
        builder.Property(x => x.Power).HasColumnName("power").HasColumnType("jsonb");

        builder.HasOne(x => x.Activity)
            .WithOne(a => a.Stream)
            .HasForeignKey<ActivityStream>(x => x.ActivityId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ActivityLapConfiguration : IEntityTypeConfiguration<ActivityLap>
{
    public void Configure(EntityTypeBuilder<ActivityLap> builder)
    {
        builder.ToTable("activity_laps");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(x => x.ActivityId).HasColumnName("activity_id");
        builder.Property(x => x.LapIndex).HasColumnName("lap_index");
        builder.Property(x => x.DistanceMeters).HasColumnName("distance_meters");
        builder.Property(x => x.ElapsedSeconds).HasColumnName("elapsed_seconds");
        builder.Property(x => x.AvgPaceSecPerKm).HasColumnName("avg_pace_sec_per_km");
        builder.Property(x => x.AvgHr).HasColumnName("avg_hr");
        builder.Property(x => x.MaxHr).HasColumnName("max_hr");
        builder.Property(x => x.AvgCadence).HasColumnName("avg_cadence");
        builder.Property(x => x.ElevationGainMeters).HasColumnName("elevation_gain_meters");

        builder.HasIndex(x => new { x.ActivityId, x.LapIndex })
            .HasDatabaseName("idx_activity_laps_activity")
            .IsUnique();

        builder.HasOne(x => x.Activity)
            .WithMany(a => a.Laps)
            .HasForeignKey(x => x.ActivityId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ActivityBestEffortConfiguration : IEntityTypeConfiguration<ActivityBestEffort>
{
    public void Configure(EntityTypeBuilder<ActivityBestEffort> builder)
    {
        builder.ToTable("activity_best_efforts");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(x => x.ActivityId).HasColumnName("activity_id");
        builder.Property(x => x.EffortName).HasColumnName("effort_name").IsRequired();
        builder.Property(x => x.DistanceMeters).HasColumnName("distance_meters");
        builder.Property(x => x.ElapsedSeconds).HasColumnName("elapsed_seconds");
        builder.Property(x => x.AvgHr).HasColumnName("avg_hr");
        builder.Property(x => x.AchievedAt).HasColumnName("achieved_at");

        builder.HasIndex(x => new { x.ActivityId, x.EffortName }).IsUnique();
        builder.HasIndex(x => new { x.EffortName, x.ElapsedSeconds })
            .HasDatabaseName("idx_best_efforts_name_time");

        builder.HasOne(x => x.Activity)
            .WithMany(a => a.BestEfforts)
            .HasForeignKey(x => x.ActivityId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class DailyHealthConfiguration : IEntityTypeConfiguration<DailyHealth>
{
    public void Configure(EntityTypeBuilder<DailyHealth> builder)
    {
        builder.ToTable("daily_health");

        builder.HasKey(x => x.Date);
        builder.Property(x => x.Date).HasColumnName("date");
        builder.Property(x => x.RestingHr).HasColumnName("resting_hr");
        builder.Property(x => x.HrvAvgMs).HasColumnName("hrv_avg_ms");
        builder.Property(x => x.HrvStatus).HasColumnName("hrv_status");
        builder.Property(x => x.SleepSeconds).HasColumnName("sleep_seconds");
        builder.Property(x => x.SleepDeepSeconds).HasColumnName("sleep_deep_seconds");
        builder.Property(x => x.SleepLightSeconds).HasColumnName("sleep_light_seconds");
        builder.Property(x => x.SleepRemSeconds).HasColumnName("sleep_rem_seconds");
        builder.Property(x => x.SleepAwakeSeconds).HasColumnName("sleep_awake_seconds");
        builder.Property(x => x.SleepScore).HasColumnName("sleep_score");
        builder.Property(x => x.BodyBatteryMax).HasColumnName("body_battery_max");
        builder.Property(x => x.BodyBatteryMin).HasColumnName("body_battery_min");
        builder.Property(x => x.StressAvg).HasColumnName("stress_avg");
        builder.Property(x => x.Steps).HasColumnName("steps");
        builder.Property(x => x.Vo2Max).HasColumnName("vo2_max");
        builder.Property(x => x.WeightKg).HasColumnName("weight_kg");
        builder.Property(x => x.RawPayload).HasColumnName("raw_payload").HasColumnType("jsonb");
        builder.Property(x => x.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("NOW()");
    }
}

internal sealed class DailyTrainingLoadConfiguration : IEntityTypeConfiguration<DailyTrainingLoad>
{
    public void Configure(EntityTypeBuilder<DailyTrainingLoad> builder)
    {
        builder.ToTable("daily_training_load");

        builder.HasKey(x => x.Date);
        builder.Property(x => x.Date).HasColumnName("date");
        builder.Property(x => x.DailyTrimp).HasColumnName("daily_trimp").HasDefaultValue(0.0);
        builder.Property(x => x.Ctl).HasColumnName("ctl").HasDefaultValue(0.0);
        builder.Property(x => x.Atl).HasColumnName("atl").HasDefaultValue(0.0);
        builder.Property(x => x.Tsb).HasColumnName("tsb").HasDefaultValue(0.0);
        builder.Property(x => x.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("NOW()");
    }
}

internal sealed class AiInsightConfiguration : IEntityTypeConfiguration<AiInsight>
{
    public void Configure(EntityTypeBuilder<AiInsight> builder)
    {
        builder.ToTable("ai_insights");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(x => x.Scope).HasColumnName("scope").IsRequired();
        builder.Property(x => x.ActivityId).HasColumnName("activity_id");
        builder.Property(x => x.PeriodStart).HasColumnName("period_start");
        builder.Property(x => x.PeriodEnd).HasColumnName("period_end");
        builder.Property(x => x.Model).HasColumnName("model").IsRequired();
        builder.Property(x => x.PromptSummary).HasColumnName("prompt_summary");
        builder.Property(x => x.ContentMd).HasColumnName("content_md").IsRequired();
        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("NOW()");

        builder.HasIndex(x => x.ActivityId).HasDatabaseName("idx_ai_insights_activity");
        builder.HasIndex(x => new { x.Scope, x.CreatedAt })
            .HasDatabaseName("idx_ai_insights_scope_date")
            .IsDescending(false, true);

        builder.HasOne(x => x.Activity)
            .WithMany(a => a.AiInsights)
            .HasForeignKey(x => x.ActivityId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class AthleteProfileConfiguration : IEntityTypeConfiguration<AthleteProfile>
{
    public void Configure(EntityTypeBuilder<AthleteProfile> builder)
    {
        builder.ToTable("athlete_profile", t =>
            t.HasCheckConstraint("ck_athlete_profile_singleton", "id = 1"));

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever()
            .HasDefaultValue(1);

        builder.Property(x => x.RestingHr).HasColumnName("resting_hr").HasDefaultValue(50);
        builder.Property(x => x.MaxHr).HasColumnName("max_hr").HasDefaultValue(190);
        builder.Property(x => x.LactateThresholdHr).HasColumnName("lactate_threshold_hr");
        builder.Property(x => x.Zone1Floor).HasColumnName("zone1_floor");
        builder.Property(x => x.Zone2Floor).HasColumnName("zone2_floor");
        builder.Property(x => x.Zone3Floor).HasColumnName("zone3_floor");
        builder.Property(x => x.Zone4Floor).HasColumnName("zone4_floor");
        builder.Property(x => x.Zone5Floor).HasColumnName("zone5_floor");
        builder.Property(x => x.ThresholdPaceSecPerKm).HasColumnName("threshold_pace_sec_per_km");
        builder.Property(x => x.TrainingMethod).HasColumnName("training_method");
        builder.Property(x => x.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("NOW()");

        builder.HasData(new AthleteProfile
        {
            Id = 1,
            RestingHr = 50,
            MaxHr = 190,
            UpdatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
        });
    }
}

internal sealed class RaceGoalConfiguration : IEntityTypeConfiguration<RaceGoal>
{
    public void Configure(EntityTypeBuilder<RaceGoal> builder)
    {
        builder.ToTable("race_goals", t =>
        {
            t.HasCheckConstraint("ck_race_goals_distance_positive", "distance_meters > 0");
            t.HasCheckConstraint("ck_race_goals_target_time_positive", "target_time_seconds > 0");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(x => x.Name).HasColumnName("name").IsRequired();
        builder.Property(x => x.RaceDate).HasColumnName("race_date");
        builder.Property(x => x.DistanceMeters).HasColumnName("distance_meters");
        builder.Property(x => x.TargetTimeSeconds).HasColumnName("target_time_seconds");
        builder.Property(x => x.IsPrimary).HasColumnName("is_primary").HasDefaultValue(false);
        builder.Property(x => x.Status).HasColumnName("status").IsRequired().HasDefaultValue("active");
        builder.Property(x => x.CompletedActivityId).HasColumnName("completed_activity_id");
        builder.Property(x => x.Notes).HasColumnName("notes");
        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("NOW()");
        builder.Property(x => x.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("NOW()");

        builder.HasIndex(x => x.RaceDate).HasDatabaseName("idx_race_goals_race_date");

        builder.HasOne(x => x.CompletedActivity)
            .WithMany()
            .HasForeignKey(x => x.CompletedActivityId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class PersonalRecordConfiguration : IEntityTypeConfiguration<PersonalRecord>
{
    public void Configure(EntityTypeBuilder<PersonalRecord> builder)
    {
        builder.ToTable("personal_records", t =>
        {
            t.HasCheckConstraint("ck_personal_records_distance_positive", "distance_meters > 0");
            t.HasCheckConstraint("ck_personal_records_time_positive", "time_seconds > 0");
        });

        builder.HasKey(x => x.DistanceKey);
        builder.Property(x => x.DistanceKey)
            .HasColumnName("distance_key")
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(x => x.DistanceMeters).HasColumnName("distance_meters");
        builder.Property(x => x.TimeSeconds).HasColumnName("time_seconds");
        builder.Property(x => x.RecordedDate).HasColumnName("recorded_date");
        builder.Property(x => x.ActivityId).HasColumnName("activity_id");
        builder.Property(x => x.Notes).HasColumnName("notes");
        builder.Property(x => x.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("NOW()");

        builder.HasOne(x => x.Activity)
            .WithMany()
            .HasForeignKey(x => x.ActivityId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
