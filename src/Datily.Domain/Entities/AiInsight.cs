namespace Datily.Domain.Entities;

public sealed class AiInsight
{
    public Guid Id { get; set; }
    public string Scope { get; set; } = string.Empty;
    public Guid? ActivityId { get; set; }
    public DateOnly? PeriodStart { get; set; }
    public DateOnly? PeriodEnd { get; set; }
    public string Model { get; set; } = string.Empty;
    public string? PromptSummary { get; set; }
    public string ContentMd { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }

    public Activity? Activity { get; set; }
}
