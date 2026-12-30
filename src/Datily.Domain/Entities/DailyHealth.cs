namespace Datily.Domain.Entities;

public sealed class DailyHealth
{
    public DateOnly Date { get; set; }
    public int? RestingHr { get; set; }
    public double? HrvAvgMs { get; set; }
    public string? HrvStatus { get; set; }
    public int? SleepSeconds { get; set; }
    public int? SleepDeepSeconds { get; set; }
    public int? SleepLightSeconds { get; set; }
    public int? SleepRemSeconds { get; set; }
    public int? SleepAwakeSeconds { get; set; }
    public int? SleepScore { get; set; }
    public int? BodyBatteryMax { get; set; }
    public int? BodyBatteryMin { get; set; }
    public int? StressAvg { get; set; }
    public int? Steps { get; set; }
    public double? Vo2Max { get; set; }
    public double? WeightKg { get; set; }
    public string? RawPayload { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
