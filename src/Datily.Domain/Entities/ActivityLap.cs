namespace Datily.Domain.Entities;

public sealed class ActivityLap
{
    public Guid Id { get; set; }
    public Guid ActivityId { get; set; }
    public int LapIndex { get; set; }
    public double DistanceMeters { get; set; }
    public double ElapsedSeconds { get; set; }
    public double? AvgPaceSecPerKm { get; set; }
    public int? AvgHr { get; set; }
    public int? MaxHr { get; set; }
    public int? AvgCadence { get; set; }
    public double? ElevationGainMeters { get; set; }

    public Activity Activity { get; set; } = null!;
}
