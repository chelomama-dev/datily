namespace Datily.Domain.Models;

public sealed record ActivitySummary(
    Guid Id,
    string GarminActivityId,
    string Name,
    string SportType,
    string? WorkoutCategory,
    DateTimeOffset StartedAt,
    int ElapsedSeconds,
    int MovingSeconds,
    double DistanceMeters,
    double? ElevationGainMeters,
    double? ElevationLossMeters,
    double? AvgPaceSecPerKm,
    double? GapSecPerKm,
    int? AvgHr,
    int? MaxHr,
    int? AvgCadence,
    int? AvgPowerWatts,
    int? Calories,
    double? Trimp,
    double? AerobicDecouplingPct,
    short? PrimaryHrZone,
    int? PrimaryHrZoneSeconds,
    double? PrimaryHrZonePct,
    short? PerceivedEffort,
    string? Notes,
    Guid? GearId,
    double? StartLat,
    double? StartLon
)
{
    private ActivitySummary() : this(
        default, string.Empty, string.Empty, string.Empty, null, default,
        0, 0, 0, null, null, null, null, null, null, null, null, null,
        null, null, null, null, null, null, null, null, null, null) { }
}

public sealed record PrimaryHrZoneSummary(
    short Zone,
    int Seconds,
    double Pct
);

public sealed record ActivityFilterQuery(
    int Limit = 30,
    string? Cursor = null,
    string? Search = null,
    string? SportType = null,
    short? PrimaryHrZone = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    double? MinDistanceMeters = null,
    double? MaxDistanceMeters = null,
    int? MinAvgHr = null,
    int? MaxAvgHr = null,
    double? MinPaceSecPerKm = null,
    double? MaxPaceSecPerKm = null,
    double? MinElevationGainMeters = null,
    double? MaxElevationGainMeters = null
);

public sealed record PagedActivitiesResult(
    IReadOnlyList<ActivitySummary> Items,
    string? NextCursor,
    bool HasMore,
    int TotalCount
);

public sealed record ActivityLap(
    int LapIndex,
    double DistanceMeters,
    double ElapsedSeconds,
    double? AvgPaceSecPerKm,
    int? AvgHr,
    int? MaxHr,
    int? AvgCadence,
    double? ElevationGainMeters
)
{
    private ActivityLap() : this(0, 0, 0, null, null, null, null, null) { }
}

public sealed record ActivityBestEffort(
    string EffortName,
    double DistanceMeters,
    double ElapsedSeconds,
    int? AvgHr,
    DateTimeOffset AchievedAt
)
{
    private ActivityBestEffort() : this(string.Empty, 0, 0, null, default) { }
}

public sealed record ActivityStreamData(
    int SampleCount,
    List<int> Timestamps,
    List<double?> Lat,
    List<double?> Lon,
    List<double?> Altitude,
    List<double?> Distance,
    List<double?> Speed,
    List<int?> HeartRate,
    List<int?> Cadence,
    List<int?> Power
);

public sealed record ParsedFitActivity(
    string SportType,
    DateTimeOffset StartedAt,
    int ElapsedSeconds,
    int MovingSeconds,
    double DistanceMeters,
    double? ElevationGainMeters,
    double? ElevationLossMeters,
    double? AvgPaceSecPerKm,
    double? GapSecPerKm,
    int? AvgHr,
    int? MaxHr,
    int? AvgCadence,
    int? AvgPowerWatts,
    int? Calories,
    double? Trimp,
    double? AerobicDecouplingPct,
    short? PrimaryHrZone,
    int? PrimaryHrZoneSeconds,
    double? PrimaryHrZonePct,
    double? StartLat,
    double? StartLon,
    ActivityStreamData Streams,
    List<ActivityLap> Laps,
    List<ActivityBestEffort> BestEfforts
);

public sealed record DailyHealth(
    DateOnly Date,
    int? RestingHr,
    double? HrvAvgMs,
    string? HrvStatus,
    int? SleepSeconds,
    int? SleepDeepSeconds,
    int? SleepLightSeconds,
    int? SleepRemSeconds,
    int? SleepAwakeSeconds,
    int? SleepScore,
    int? BodyBatteryMax,
    int? BodyBatteryMin,
    int? StressAvg,
    int? Steps,
    double? Vo2Max,
    double? WeightKg
);

public sealed record DailyTrainingLoad(
    DateOnly Date,
    double DailyTrimp,
    double Ctl,
    double Atl,
    double Tsb
);

public sealed record CreateGearCommand(
    string Name,
    string? Brand,
    string? Model,
    decimal MaxDistanceKm = 700,
    decimal InitialDistanceKm = 0,
    bool IsDefault = false,
    DateOnly? PurchasedAt = null,
    string? Notes = null
);

public sealed record UpdateGearCommand(
    string Name,
    string? Brand,
    string? Model,
    decimal MaxDistanceKm = 700,
    decimal InitialDistanceKm = 0,
    bool IsDefault = false,
    bool Retired = false,
    DateOnly? PurchasedAt = null,
    string? Notes = null
);

public sealed record SyncResult(
    int ActivitiesImported,
    int HealthDaysUpdated,
    int TrainingLoadDaysRecalculated,
    DateTimeOffset CompletedAt,
    string? Warning = null
);

public sealed record AthleteHeartRateProfile(
    int RestingHr,
    int MaxHr,
    int? LactateThresholdHr,
    int? Zone1Floor,
    int? Zone2Floor,
    int? Zone3Floor,
    int? Zone4Floor,
    int? Zone5Floor,
    string? TrainingMethod,
    string Sport = "RUNNING"
);

public sealed record RacePrediction(
    double TargetDistanceMeters,
    double EstimatedSeconds,
    double FastSeconds,
    double SlowSeconds,
    double TargetPaceSecPerKm,
    string? SourceEffortName = null,
    double? SourceDistanceMeters = null,
    double? SourceElapsedSeconds = null
);

public sealed record RaceGoalSummary(
    Guid Id,
    string Name,
    DateOnly RaceDate,
    double DistanceMeters,
    int TargetTimeSeconds,
    bool IsPrimary,
    string Status,
    Guid? CompletedActivityId,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
)
{
    private RaceGoalSummary() : this(
        default, string.Empty, default, 0, 0, false, "active", null, null, default, default) { }
}

public sealed record LinkedActivitySummary(
    Guid Id,
    string Name,
    DateTimeOffset StartedAt,
    double DistanceMeters,
    int ElapsedSeconds,
    int MovingSeconds,
    double? AvgPaceSecPerKm,
    int? AvgHr
)
{
    private LinkedActivitySummary() : this(default, string.Empty, default, 0, 0, 0, null, null) { }
}

public sealed record RaceGoalProgress(
    RaceGoalSummary Goal,
    int DaysRemaining,
    double TargetPaceSecPerKm,
    RacePrediction? CurrentEstimate,
    double? GapSeconds,
    double? GapSecPerKm,
    LinkedActivitySummary? LinkedActivity = null,
    double? LinkedTimeGapSeconds = null,
    double? LinkedPaceGapSecPerKm = null
);

public sealed record LinkRaceGoalActivityCommand(Guid ActivityId);

public enum DeleteRaceGoalResult
{
    Deleted,
    NotFound,
    LinkedToActivity
}

public enum LinkRaceGoalResult
{
    Linked,
    GoalNotFound,
    ActivityNotFound
}

public sealed record PersonalRecordSummary(
    string DistanceKey,
    double DistanceMeters,
    int TimeSeconds,
    DateOnly? RecordedDate,
    Guid? ActivityId,
    string? Notes,
    DateTimeOffset UpdatedAt,
    LinkedActivitySummary? LinkedActivity = null
);

public sealed record UpsertPersonalRecordCommand(
    int? TimeSeconds = null,
    DateOnly? RecordedDate = null,
    Guid? ActivityId = null,
    string? Notes = null
);

public enum UpsertPersonalRecordResult
{
    Saved,
    InvalidDistance,
    InvalidTime,
    ActivityNotFound
}

public sealed record CreateRaceGoalCommand(
    string Name,
    DateOnly RaceDate,
    double DistanceMeters,
    int TargetTimeSeconds,
    bool IsPrimary = false,
    string? Notes = null
);

public sealed record UpdateRaceGoalCommand(
    string Name,
    DateOnly RaceDate,
    double DistanceMeters,
    int TargetTimeSeconds,
    bool IsPrimary = false,
    string Status = "active",
    Guid? CompletedActivityId = null,
    string? Notes = null
);

public sealed record BackfillBatchResult(
    int TotalGarminActivities,
    int AlreadyImported,
    int ImportedInBatch,
    int FailedInBatch,
    int Remaining,
    int TrainingLoadDaysRecalculated,
    bool HasMore,
    IReadOnlyList<string> Errors,
    DateTimeOffset CompletedAt,
    string? Warning = null
);

public sealed record HealthBackfillResult(
    DateOnly StartDate,
    DateOnly EndDate,
    int HealthDaysUpdated,
    DateTimeOffset CompletedAt,
    string? Warning = null
);
