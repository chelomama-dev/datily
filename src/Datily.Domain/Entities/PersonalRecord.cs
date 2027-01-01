namespace Datily.Domain.Entities;

public sealed class PersonalRecord
{
    public string DistanceKey { get; set; } = string.Empty;
    public double DistanceMeters { get; set; }
    public int TimeSeconds { get; set; }
    public DateOnly? RecordedDate { get; set; }
    public Guid? ActivityId { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Activity? Activity { get; set; }
}
