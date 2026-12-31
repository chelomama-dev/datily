namespace Datily.Domain.Entities;

public sealed class RaceGoal
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateOnly RaceDate { get; set; }
    public double DistanceMeters { get; set; }
    public int TargetTimeSeconds { get; set; }
    public bool IsPrimary { get; set; }
    public string Status { get; set; } = "active";
    public Guid? CompletedActivityId { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Activity? CompletedActivity { get; set; }
}
