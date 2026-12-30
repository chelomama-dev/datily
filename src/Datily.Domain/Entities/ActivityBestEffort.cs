namespace Datily.Domain.Entities;

public sealed class ActivityBestEffort
{
    public Guid Id { get; set; }
    public Guid ActivityId { get; set; }
    public string EffortName { get; set; } = string.Empty;
    public double DistanceMeters { get; set; }
    public double ElapsedSeconds { get; set; }
    public int? AvgHr { get; set; }
    public DateTimeOffset AchievedAt { get; set; }

    public Activity Activity { get; set; } = null!;
}
