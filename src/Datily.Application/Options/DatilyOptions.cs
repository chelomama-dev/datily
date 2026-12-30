namespace Datily.Application.Options;

public sealed class DatilyOptions
{
    public string DatabaseUrl { get; init; } = string.Empty;
    public string GarminPersonalApiKey { get; init; } = string.Empty;
    public string SyncSecret { get; init; } = string.Empty;
    public string? SupabaseUrl { get; init; }
    public string? SupabaseServiceRoleKey { get; init; }
    public string SupabaseFitBucket { get; init; } = "fit-files";

    public int AthleteRestingHr { get; init; } = 50;
    public int AthleteMaxHr { get; init; } = 190;
    public double AthleteThresholdPaceSecPerKm { get; init; } = 270;
}
