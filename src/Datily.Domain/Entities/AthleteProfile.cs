namespace Datily.Domain.Entities;

public sealed class AthleteProfile
{
    public int Id { get; set; } = 1;
    public int RestingHr { get; set; } = 50;
    public int MaxHr { get; set; } = 190;
    public int? LactateThresholdHr { get; set; }
    public int? Zone1Floor { get; set; }
    public int? Zone2Floor { get; set; }
    public int? Zone3Floor { get; set; }
    public int? Zone4Floor { get; set; }
    public int? Zone5Floor { get; set; }
    public double? ThresholdPaceSecPerKm { get; set; }
    public string? TrainingMethod { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
