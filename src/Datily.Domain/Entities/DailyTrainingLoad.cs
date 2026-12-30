namespace Datily.Domain.Entities;

public sealed class DailyTrainingLoad
{
    public DateOnly Date { get; set; }
    public double DailyTrimp { get; set; }
    public double Ctl { get; set; }
    public double Atl { get; set; }
    public double Tsb { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
