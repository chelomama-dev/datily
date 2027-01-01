namespace Datily.Domain.Entities;

public sealed class Activity
{
    public Guid Id { get; set; }
    public string GarminActivityId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string SportType { get; set; } = "running";
    public string? WorkoutCategory { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public int ElapsedSeconds { get; set; }
    public int MovingSeconds { get; set; }
    public double DistanceMeters { get; set; }
    public double? ElevationGainMeters { get; set; }
    public double? ElevationLossMeters { get; set; }
    public double? AvgPaceSecPerKm { get; set; }
    public double? GapSecPerKm { get; set; }
    public int? AvgHr { get; set; }
    public int? MaxHr { get; set; }
    public int? AvgCadence { get; set; }
    public int? AvgPowerWatts { get; set; }
    public int? Calories { get; set; }
    public double? Trimp { get; set; }
    public double? AerobicDecouplingPct { get; set; }
    public short? PrimaryHrZone { get; set; }
    public int? PrimaryHrZoneSeconds { get; set; }
    public double? PrimaryHrZonePct { get; set; }
    public short? PerceivedEffort { get; set; }
    public string? Notes { get; set; }
    public Guid? GearId { get; set; }
    public string? FitStoragePath { get; set; }
    public double? StartLat { get; set; }
    public double? StartLon { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Gear? Gear { get; set; }
    public ActivityStream? Stream { get; set; }
    public ICollection<ActivityLap> Laps { get; set; } = [];
    public ICollection<ActivityBestEffort> BestEfforts { get; set; } = [];
    public ICollection<AiInsight> AiInsights { get; set; } = [];
}
