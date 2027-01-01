using Datily.Application.Abstractions;
using Datily.Application.Services;
using Datily.Domain.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Datily.Application.Tests;

public sealed class SyncGarminServiceTests
{
    [Fact]
    public async Task RunBackfillBatchAsync_ImportsNewestMissingFirst_AndReportsRemaining()
    {
        var repo = new FakeRepository(["101"]);
        var garmin = new FakeGarminClient([
            new GarminActivitySummary(104, "Tempo Run", "running"),
            new GarminActivitySummary(103, "Easy Run", "running"),
            new GarminActivitySummary(102, "Long Run", "running"),
            new GarminActivitySummary(101, "Already Imported", "running")
        ]);
        var parser = new FakeFitParser();
        var storage = new FakeFitStorage();

        var sut = new SyncGarminService(repo, garmin, parser, storage, NullLogger<SyncGarminService>.Instance);

        var first = await sut.RunBackfillBatchAsync(batchSize: 2);

        Assert.Equal(4, first.TotalGarminActivities);
        Assert.Equal(1, first.AlreadyImported);
        Assert.Equal(2, first.ImportedInBatch);
        Assert.Equal(0, first.FailedInBatch);
        Assert.Equal(1, first.Remaining);
        Assert.True(first.HasMore);
        Assert.Equal(["104", "103"], repo.PersistedIds);
        Assert.NotNull(parser.LastUsedHrProfile);
        Assert.Equal(44, parser.LastUsedHrProfile!.RestingHr);

        // Second call resumes seamlessly and imports the remaining run
        var second = await sut.RunBackfillBatchAsync(batchSize: 2);
        Assert.Equal(1, second.ImportedInBatch);
        Assert.Equal(0, second.Remaining);
        Assert.False(second.HasMore);
        Assert.Equal(["104", "103", "102"], repo.PersistedIds);
    }

    [Fact]
    public async Task RunHealthBackfillAsync_RejectsRangeOver366Days()
    {
        var repo = new FakeRepository([]);
        var garmin = new FakeGarminClient([]);
        var sut = new SyncGarminService(repo, garmin, new FakeFitParser(), new FakeFitStorage(), NullLogger<SyncGarminService>.Instance);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            sut.RunHealthBackfillAsync(new DateOnly(2024, 1, 1), new DateOnly(2025, 1, 2)));
    }

    private sealed class FakeGarminClient(IReadOnlyList<GarminActivitySummary> activities) : IGarminPersonalApiClient
    {
        public bool IsConfigured => true;
        public Task<(string AccessToken, DateTimeOffset ExpiresAt)> GetAccessTokenAsync(CancellationToken ct = default) =>
            Task.FromResult(("tok", DateTimeOffset.UtcNow.AddHours(1)));
        public Task<IReadOnlyList<GarminActivitySummary>> GetActivitiesAsync(int start = 0, int limit = 20, string? activityType = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<GarminActivitySummary>>(activities.Skip(start).Take(limit).ToList());
        public Task<IReadOnlyList<GarminActivitySummary>> GetAllActivitiesAsync(string? activityType = null, CancellationToken ct = default) =>
            Task.FromResult(activities);
        public Task<byte[]> DownloadOriginalFitAsync(string garminActivityId, CancellationToken ct = default) =>
            Task.FromResult(new byte[] { 1, 2, 3 });
        public Task<IReadOnlyList<GarminDailyHealthRecord>> GetDailyHealthRangeAsync(DateOnly startDate, DateOnly endDate, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<GarminDailyHealthRecord>>([]);
        public Task<AthleteHeartRateProfile?> GetHeartRateZonesAsync(CancellationToken ct = default) =>
            Task.FromResult<AthleteHeartRateProfile?>(new AthleteHeartRateProfile(44, 196, 174, 110, 130, 150, 168, 182, "LTHR"));
    }

    private sealed class FakeFitParser : IFitFileParser
    {
        public AthleteHeartRateProfile? LastUsedHrProfile { get; private set; }

        public ParsedFitActivity Parse(byte[] fitBytes, AthleteHeartRateProfile? hrProfile = null)
        {
            LastUsedHrProfile = hrProfile;
            return new ParsedFitActivity(
                "running", DateTimeOffset.UtcNow, 1800, 1800, 6000, 40, 40, 300, 295,
                150, 172, 176, null, 450, 65.0, 2.1, 3, 1200, 66.7, null, null,
                new ActivityStreamData(0, [], [], [], [], [], [], [], [], []),
                [], []);
        }
    }

    private sealed class FakeFitStorage : IFitStorageService
    {
        public bool IsConfigured => false;
        public Task<string?> UploadFitAsync(string garminActivityId, DateTimeOffset startedAt, byte[] fitBytes, CancellationToken ct = default) =>
            Task.FromResult<string?>(null);
    }

    private sealed class FakeRepository(IEnumerable<string> existingIds) : IDatilyRepository
    {
        private readonly HashSet<string> _ids = [.. existingIds];
        public List<string> PersistedIds { get; } = [];
        private AthleteHeartRateProfile? _profile;

        public Task<HashSet<string>> GetImportedGarminActivityIdsAsync(CancellationToken ct = default) => Task.FromResult(new HashSet<string>(_ids));
        public Task<IReadOnlyList<(Guid Id, string GarminActivityId, DateTimeOffset StartedAt)>> GetActivitiesMissingFitStorageAsync(int limit, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<(Guid, string, DateTimeOffset)>>([]);
        public Task<Guid?> GetDefaultGearIdAsync(CancellationToken ct = default) => Task.FromResult<Guid?>(null);
        public Task<AthleteHeartRateProfile?> GetAthleteHeartRateProfileAsync(CancellationToken ct = default) => Task.FromResult(_profile);
        public Task UpsertAthleteHeartRateProfileAsync(AthleteHeartRateProfile profile, CancellationToken ct = default) { _profile = profile; return Task.CompletedTask; }
        public Task PersistActivityAsync(string garminActivityId, string name, ParsedFitActivity parsed, Guid? gearId, string? fitStoragePath = null, CancellationToken ct = default)
        {
            _ids.Add(garminActivityId);
            PersistedIds.Add(garminActivityId);
            return Task.CompletedTask;
        }
        public Task UpdateFitStoragePathAsync(Guid activityId, string fitStoragePath, CancellationToken ct = default) => Task.CompletedTask;
        public Task UpsertDailyHealthAsync(DailyHealth health, string? rawPayloadJson, CancellationToken ct = default) => Task.CompletedTask;
        public Task<int> RecalculateTrainingLoadAsync(CancellationToken ct = default) => Task.FromResult(10);
        public Task RecordSyncSuccessAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task RecordSyncErrorAsync(string error, CancellationToken ct = default) => Task.CompletedTask;
        public Task<PagedActivitiesResult> GetActivitiesAsync(ActivityFilterQuery query, CancellationToken ct = default) => Task.FromResult(new PagedActivitiesResult([], null, false, 0));
        public Task<(ActivitySummary Activity, IReadOnlyList<ActivityLap> Laps, IReadOnlyList<ActivityBestEffort> BestEfforts)?> GetActivityDetailAsync(Guid id, CancellationToken ct = default) => Task.FromResult<(ActivitySummary, IReadOnlyList<ActivityLap>, IReadOnlyList<ActivityBestEffort>)?>(null);
        public Task<object?> GetActivityStreamsRawAsync(Guid id, CancellationToken ct = default) => Task.FromResult<object?>(null);
        public Task<IReadOnlyList<ActivityBestEffort>> GetRecentBestEffortsAsync(int days, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ActivityBestEffort>>([]);
        public Task<IReadOnlyList<object>> GetTrainingLoadAsync(int days, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<object>>([]);
        public Task<IReadOnlyList<object>> GetDailyHealthAsync(int days, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<object>>([]);
        public Task<IReadOnlyList<object>> GetGearAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<object>>([]);
        public Task<Guid> CreateGearAsync(CreateGearCommand command, CancellationToken ct = default) => Task.FromResult(Guid.NewGuid());
        public Task<bool> UpdateGearAsync(Guid id, UpdateGearCommand command, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> DeleteGearAsync(Guid id, CancellationToken ct = default) => Task.FromResult(true);
        public Task<IReadOnlyList<RaceGoalSummary>> GetRaceGoalsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<RaceGoalSummary>>([]);
        public Task<IReadOnlyDictionary<Guid, LinkedActivitySummary>> GetLinkedActivitiesByIdsAsync(IReadOnlyCollection<Guid> activityIds, CancellationToken ct = default) => Task.FromResult<IReadOnlyDictionary<Guid, LinkedActivitySummary>>(new Dictionary<Guid, LinkedActivitySummary>());
        public Task<Guid> CreateRaceGoalAsync(CreateRaceGoalCommand command, CancellationToken ct = default) => Task.FromResult(Guid.NewGuid());
        public Task<bool> UpdateRaceGoalAsync(Guid id, UpdateRaceGoalCommand command, CancellationToken ct = default) => Task.FromResult(true);
        public Task<LinkRaceGoalResult> LinkRaceGoalActivityAsync(Guid goalId, Guid activityId, CancellationToken ct = default) => Task.FromResult(LinkRaceGoalResult.Linked);
        public Task<bool> UnlinkRaceGoalActivityAsync(Guid goalId, CancellationToken ct = default) => Task.FromResult(true);
        public Task<DeleteRaceGoalResult> DeleteRaceGoalAsync(Guid id, CancellationToken ct = default) => Task.FromResult(DeleteRaceGoalResult.Deleted);
        public Task<IReadOnlyList<PersonalRecordSummary>> GetPersonalRecordsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PersonalRecordSummary>>([]);
        public Task<UpsertPersonalRecordResult> UpsertPersonalRecordAsync(string distanceKey, UpsertPersonalRecordCommand command, CancellationToken ct = default) => Task.FromResult(UpsertPersonalRecordResult.Saved);
        public Task<bool> DeletePersonalRecordAsync(string distanceKey, CancellationToken ct = default) => Task.FromResult(true);
    }
}
