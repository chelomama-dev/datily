using Datily.Domain.Models;

namespace Datily.Application.Abstractions;

public sealed record GarminActivitySummary(long ActivityId, string Name, string TypeKey);

public sealed record GarminDailyHealthRecord(DailyHealth Health, string? RawPayloadJson);

public interface IGarminPersonalApiClient
{
    bool IsConfigured { get; }
    Task<(string AccessToken, DateTimeOffset ExpiresAt)> GetAccessTokenAsync(CancellationToken ct = default);
    Task<IReadOnlyList<GarminActivitySummary>> GetActivitiesAsync(int start = 0, int limit = 20, string? activityType = null, CancellationToken ct = default);
    Task<IReadOnlyList<GarminActivitySummary>> GetAllActivitiesAsync(string? activityType = null, CancellationToken ct = default);
    Task<byte[]> DownloadOriginalFitAsync(string garminActivityId, CancellationToken ct = default);
    Task<IReadOnlyList<GarminDailyHealthRecord>> GetDailyHealthRangeAsync(DateOnly startDate, DateOnly endDate, CancellationToken ct = default);
    Task<AthleteHeartRateProfile?> GetHeartRateZonesAsync(CancellationToken ct = default);
}

public interface IFitFileParser
{
    ParsedFitActivity Parse(byte[] fitBytes, AthleteHeartRateProfile? hrProfile = null);
}

public interface IFitStorageService
{
    bool IsConfigured { get; }
    Task<string?> UploadFitAsync(string garminActivityId, DateTimeOffset startedAt, byte[] fitBytes, CancellationToken ct = default);
}

public interface IDatilyRepository
{
    Task<HashSet<string>> GetImportedGarminActivityIdsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<(Guid Id, string GarminActivityId, DateTimeOffset StartedAt)>> GetActivitiesMissingFitStorageAsync(int limit, CancellationToken ct = default);
    Task<Guid?> GetDefaultGearIdAsync(CancellationToken ct = default);
    Task<AthleteHeartRateProfile?> GetAthleteHeartRateProfileAsync(CancellationToken ct = default);
    Task UpsertAthleteHeartRateProfileAsync(AthleteHeartRateProfile profile, CancellationToken ct = default);
    Task PersistActivityAsync(string garminActivityId, string name, ParsedFitActivity parsed, Guid? gearId, string? fitStoragePath = null, CancellationToken ct = default);
    Task UpdateFitStoragePathAsync(Guid activityId, string fitStoragePath, CancellationToken ct = default);
    Task UpsertDailyHealthAsync(DailyHealth health, string? rawPayloadJson, CancellationToken ct = default);
    Task<int> RecalculateTrainingLoadAsync(CancellationToken ct = default);
    Task RecordSyncSuccessAsync(CancellationToken ct = default);
    Task RecordSyncErrorAsync(string error, CancellationToken ct = default);

    Task<IReadOnlyList<ActivitySummary>> GetActivitiesAsync(int limit, int offset, CancellationToken ct = default);
    Task<(ActivitySummary Activity, IReadOnlyList<ActivityLap> Laps, IReadOnlyList<ActivityBestEffort> BestEfforts)?> GetActivityDetailAsync(Guid id, CancellationToken ct = default);
    Task<object?> GetActivityStreamsRawAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ActivityBestEffort>> GetRecentBestEffortsAsync(int days, CancellationToken ct = default);
    Task<IReadOnlyList<object>> GetTrainingLoadAsync(int days, CancellationToken ct = default);
    Task<IReadOnlyList<object>> GetDailyHealthAsync(int days, CancellationToken ct = default);
    Task<IReadOnlyList<object>> GetGearAsync(CancellationToken ct = default);
    Task<Guid> CreateGearAsync(CreateGearCommand command, CancellationToken ct = default);

    Task<IReadOnlyList<RaceGoalSummary>> GetRaceGoalsAsync(CancellationToken ct = default);
    Task<Guid> CreateRaceGoalAsync(CreateRaceGoalCommand command, CancellationToken ct = default);
    Task<bool> UpdateRaceGoalAsync(Guid id, UpdateRaceGoalCommand command, CancellationToken ct = default);
    Task<bool> DeleteRaceGoalAsync(Guid id, CancellationToken ct = default);
}
