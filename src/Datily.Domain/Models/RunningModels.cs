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
        null, null, null, null, null, null, null) { }
}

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

public sealed record SyncResult(
    int ActivitiesImported,
    int HealthDaysUpdated,
    int TrainingLoadDaysRecalculated,
    DateTimeOffset CompletedAt,
    string? Warning = null
);
