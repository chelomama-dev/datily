using Datily.Application.Abstractions;
using Datily.Application.Options;
using Datily.Application.Services;
using Datily.Domain.Models;
using Datily.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var options = new DatilyOptions
{
    DatabaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL") ?? builder.Configuration["DATABASE_URL"] ?? string.Empty,
    GarminPersonalApiKey = Environment.GetEnvironmentVariable("GARMIN_PERSONAL_API_KEY") ?? builder.Configuration["GARMIN_PERSONAL_API_KEY"] ?? string.Empty,
    SyncSecret = Environment.GetEnvironmentVariable("SYNC_SECRET") ?? builder.Configuration["SYNC_SECRET"] ?? string.Empty,
    SupabaseUrl = Environment.GetEnvironmentVariable("SUPABASE_URL") ?? builder.Configuration["SUPABASE_URL"],
    SupabaseServiceRoleKey = Environment.GetEnvironmentVariable("SUPABASE_SERVICE_ROLE_KEY") ?? builder.Configuration["SUPABASE_SERVICE_ROLE_KEY"],
    SupabaseFitBucket = Environment.GetEnvironmentVariable("SUPABASE_FIT_BUCKET") ?? builder.Configuration["SUPABASE_FIT_BUCKET"] ?? "fit-files",
    AthleteRestingHr = int.TryParse(Environment.GetEnvironmentVariable("ATHLETE_RESTING_HR"), out var rhr) ? rhr : 50,
    AthleteMaxHr = int.TryParse(Environment.GetEnvironmentVariable("ATHLETE_MAX_HR"), out var mhr) ? mhr : 190,
    AthleteThresholdPaceSecPerKm = double.TryParse(Environment.GetEnvironmentVariable("ATHLETE_THRESHOLD_PACE_SEC_PER_KM"), out var tp) ? tp : 270
};

builder.Services.AddSingleton(options);
builder.Services.AddDatilyInfrastructure();

builder.Services.AddCors(cors =>
{
    cors.AddDefaultPolicy(policy => policy
        .AllowAnyOrigin()
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var app = builder.Build();
app.UseCors();

app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    service = "Datily.Api",
    garminConfigured = !string.IsNullOrWhiteSpace(options.GarminPersonalApiKey),
    dbConfigured = !string.IsNullOrWhiteSpace(options.DatabaseUrl),
    storageConfigured = !string.IsNullOrWhiteSpace(options.SupabaseUrl) && !string.IsNullOrWhiteSpace(options.SupabaseServiceRoleKey),
    timestamp = DateTimeOffset.UtcNow
}));

static bool IsAuthorizedSync(HttpRequest req, DatilyOptions options)
{
    if (string.IsNullOrWhiteSpace(options.SyncSecret))
    {
        return true;
    }

    var provided = req.Headers["X-Sync-Secret"].FirstOrDefault();
    return string.Equals(provided, options.SyncSecret, StringComparison.Ordinal);
}

app.MapPost("/api/sync", async (
    HttpRequest req,
    SyncGarminService sync,
    int? activityLimit,
    int? healthDays,
    CancellationToken ct) =>
{
    if (!IsAuthorizedSync(req, options))
    {
        return Results.Unauthorized();
    }

    var result = await sync.RunIncrementalSyncAsync(activityLimit ?? 20, healthDays ?? 7, ct);
    return Results.Ok(result);
});

app.MapPost("/api/sync/backfill", async (
    HttpRequest req,
    SyncGarminService sync,
    int? batchSize,
    bool? skipFitStorage,
    CancellationToken ct) =>
{
    if (!IsAuthorizedSync(req, options))
    {
        return Results.Unauthorized();
    }

    var result = await sync.RunBackfillBatchAsync(batchSize ?? 25, skipFitStorage ?? false, ct);
    return Results.Ok(result);
});

app.MapPost("/api/sync/backfill/health", async (
    HttpRequest req,
    SyncGarminService sync,
    DateOnly startDate,
    DateOnly endDate,
    CancellationToken ct) =>
{
    if (!IsAuthorizedSync(req, options))
    {
        return Results.Unauthorized();
    }

    try
    {
        var result = await sync.RunHealthBackfillAsync(startDate, endDate, ct);
        return Results.Ok(result);
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapGet("/api/profile/hr-zones", async (IDatilyRepository repo, CancellationToken ct) =>
{
    var profile = await repo.GetAthleteHeartRateProfileAsync(ct);
    return profile is null ? Results.NotFound() : Results.Ok(profile);
});

app.MapGet("/api/activities", async (IDatilyRepository repo, int limit = 30, int offset = 0, CancellationToken ct = default) =>
    Results.Ok(await repo.GetActivitiesAsync(limit, offset, ct)));

app.MapGet("/api/activities/{id:guid}", async (Guid id, IDatilyRepository repo, CancellationToken ct) =>
{
    var detail = await repo.GetActivityDetailAsync(id, ct);
    return detail is null
        ? Results.NotFound()
        : Results.Ok(new { activity = detail.Value.Activity, laps = detail.Value.Laps, bestEfforts = detail.Value.BestEfforts });
});

app.MapGet("/api/activities/{id:guid}/streams", async (Guid id, IDatilyRepository repo, CancellationToken ct) =>
{
    var streams = await repo.GetActivityStreamsRawAsync(id, ct);
    return streams is null ? Results.NotFound() : Results.Ok(streams);
});

app.MapGet("/api/training-load", async (IDatilyRepository repo, int days = 90, CancellationToken ct = default) =>
    Results.Ok(await repo.GetTrainingLoadAsync(days, ct)));

app.MapGet("/api/health/daily", async (IDatilyRepository repo, int days = 30, CancellationToken ct = default) =>
    Results.Ok(await repo.GetDailyHealthAsync(days, ct)));

app.MapGet("/api/gear", async (IDatilyRepository repo, CancellationToken ct) =>
    Results.Ok(await repo.GetGearAsync(ct)));

app.MapPost("/api/gear", async (CreateGearCommand command, IDatilyRepository repo, CancellationToken ct) =>
{
    var id = await repo.CreateGearAsync(command, ct);
    return Results.Created($"/api/gear/{id}", new { id });
});

app.MapGet("/api/race-goals", async (
    IDatilyRepository repo,
    RunningAnalyticsService analytics,
    int? effortWindowDays,
    CancellationToken ct) =>
{
    var goals = await repo.GetRaceGoalsAsync(ct);
    var recentEfforts = await repo.GetRecentBestEffortsAsync(effortWindowDays ?? 90, ct);
    var today = DateOnly.FromDateTime(DateTime.UtcNow);

    var evaluated = goals
        .Select(g => analytics.EvaluateRaceGoal(g, recentEfforts, today))
        .ToList();

    return Results.Ok(evaluated);
});

app.MapPost("/api/race-goals", async (CreateRaceGoalCommand command, IDatilyRepository repo, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(command.Name) || command.DistanceMeters <= 0 || command.TargetTimeSeconds <= 0)
    {
        return Results.BadRequest(new { error = "Name, positive DistanceMeters, and positive TargetTimeSeconds are required." });
    }

    var id = await repo.CreateRaceGoalAsync(command, ct);
    return Results.Created($"/api/race-goals/{id}", new { id });
});

app.MapPut("/api/race-goals/{id:guid}", async (Guid id, UpdateRaceGoalCommand command, IDatilyRepository repo, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(command.Name) || command.DistanceMeters <= 0 || command.TargetTimeSeconds <= 0)
    {
        return Results.BadRequest(new { error = "Name, positive DistanceMeters, and positive TargetTimeSeconds are required." });
    }

    var updated = await repo.UpdateRaceGoalAsync(id, command, ct);
    return updated ? Results.NoContent() : Results.NotFound();
});

app.MapDelete("/api/race-goals/{id:guid}", async (Guid id, IDatilyRepository repo, CancellationToken ct) =>
{
    var deleted = await repo.DeleteRaceGoalAsync(id, ct);
    return deleted ? Results.NoContent() : Results.NotFound();
});

app.Run();
