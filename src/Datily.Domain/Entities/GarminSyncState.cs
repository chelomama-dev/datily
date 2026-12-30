namespace Datily.Domain.Entities;

public sealed class GarminSyncState
{
    public int Id { get; set; } = 1;
    public DateTimeOffset? LastActivitySync { get; set; }
    public DateOnly? LastHealthSync { get; set; }
    public string LastSyncStatus { get; set; } = "never";
    public string? LastError { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
