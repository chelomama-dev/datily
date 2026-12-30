namespace Datily.Domain.Entities;

public sealed class Gear
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Brand { get; set; }
    public string? Model { get; set; }
    public decimal MaxDistanceKm { get; set; } = 700m;
    public decimal InitialDistanceKm { get; set; }
    public bool IsDefault { get; set; }
    public bool Retired { get; set; }
    public DateOnly? PurchasedAt { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public ICollection<Activity> Activities { get; set; } = [];
}
