namespace Datily.Domain.Entities;

public sealed class ActivityStream
{
    public Guid ActivityId { get; set; }
    public int SampleCount { get; set; }
    public string Timestamps { get; set; } = "[]";
    public string? Lat { get; set; }
    public string? Lon { get; set; }
    public string? Altitude { get; set; }
    public string? Distance { get; set; }
    public string? Speed { get; set; }
    public string? HeartRate { get; set; }
    public string? Cadence { get; set; }
    public string? Power { get; set; }

    public Activity Activity { get; set; } = null!;
}
