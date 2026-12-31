using Datily.Application.Abstractions;
using Datily.Domain.Models;
using Microsoft.Extensions.Logging;

namespace Datily.Application.Services;

public sealed class SyncGarminService(
    IDatilyRepository repository,
    IGarminPersonalApiClient garmin,
    IFitFileParser fitParser,
    IFitStorageService fitStorage,
    ILogger<SyncGarminService> logger)
{
    public async Task<SyncResult> RunIncrementalSyncAsync(int activityLimit = 20, int healthDays = 7, CancellationToken ct = default)
    {
        if (!garmin.IsConfigured)
        {
            return new SyncResult(0, 0, 0, DateTimeOffset.UtcNow, "GARMIN_PERSONAL_API_KEY is not configured yet.");
        }

        var importedActivities = 0;
        var updatedHealthDays = 0;

        try
        {
            var hrProfile = await ResolveHeartRateProfileAsync(ct);
            var existingIds = await repository.GetImportedGarminActivityIdsAsync(ct);
            var defaultGearId = await repository.GetDefaultGearIdAsync(ct);

            var recent = await garmin.GetActivitiesAsync(0, activityLimit, activityType: "running", ct);
            foreach (var item in recent)
            {
                var idStr = item.ActivityId.ToString();
                if (existingIds.Contains(idStr)) continue;

                try
                {
                    var fitBytes = await garmin.DownloadOriginalFitAsync(idStr, ct);
                    var parsed = fitParser.Parse(fitBytes, hrProfile);
                    string? fitStoragePath = null;
                    if (fitStorage.IsConfigured)
                    {
                        fitStoragePath = await fitStorage.UploadFitAsync(idStr, parsed.StartedAt, fitBytes, ct);
                    }

                    await repository.PersistActivityAsync(idStr, item.Name, parsed, defaultGearId, fitStoragePath, ct);
                    importedActivities++;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to import Garmin activity {ActivityId}", idStr);
                }
            }

            if (fitStorage.IsConfigured)
            {
                var missingFit = await repository.GetActivitiesMissingFitStorageAsync(activityLimit, ct);
                foreach (var activity in missingFit)
                {
                    try
                    {
                        var fitBytes = await garmin.DownloadOriginalFitAsync(activity.GarminActivityId, ct);
                        var path = await fitStorage.UploadFitAsync(activity.GarminActivityId, activity.StartedAt, fitBytes, ct);
                        if (!string.IsNullOrWhiteSpace(path))
                        {
                            await repository.UpdateFitStoragePathAsync(activity.Id, path, ct);
                        }
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Failed to backfill FIT storage for activity {ActivityId}", activity.GarminActivityId);
                    }
                }
            }

            if (healthDays > 0)
            {
                var today = DateOnly.FromDateTime(DateTime.UtcNow);
                var startDay = today.AddDays(-(healthDays - 1));
                var healthRecords = await garmin.GetDailyHealthRangeAsync(startDay, today, ct);

                foreach (var record in healthRecords)
                {
                    await repository.UpsertDailyHealthAsync(record.Health, record.RawPayloadJson, ct);
                    updatedHealthDays++;
                }
            }

            var loadDays = await repository.RecalculateTrainingLoadAsync(ct);
            await repository.RecordSyncSuccessAsync(ct);

            return new SyncResult(importedActivities, updatedHealthDays, loadDays, DateTimeOffset.UtcNow);
        }
        catch (Exception ex)
        {
            await repository.RecordSyncErrorAsync(ex.Message, ct);
            throw;
        }
    }

    public async Task<BackfillBatchResult> RunBackfillBatchAsync(
        int batchSize = 25,
        bool skipFitStorage = false,
        CancellationToken ct = default)
    {
        if (!garmin.IsConfigured)
        {
            return new BackfillBatchResult(
                0, 0, 0, 0, 0, 0, false, [], DateTimeOffset.UtcNow,
                "GARMIN_PERSONAL_API_KEY is not configured yet.");
        }

        var clampedBatch = Math.Clamp(batchSize, 1, 50);
        var errors = new List<string>();
        var imported = 0;
        var failed = 0;

        try
        {
            var hrProfile = await ResolveHeartRateProfileAsync(ct);
            var existingIds = await repository.GetImportedGarminActivityIdsAsync(ct);
            var defaultGearId = await repository.GetDefaultGearIdAsync(ct);

            var allRunning = await garmin.GetAllActivitiesAsync(activityType: "running", ct);
            // Garmin returns newest-first, so taking the first N missing activities brings recent runs in immediately.
            var missing = allRunning
                .Where(a => !existingIds.Contains(a.ActivityId.ToString()))
                .ToList();

            var batch = missing.Take(clampedBatch).ToList();

            foreach (var item in batch)
            {
                var idStr = item.ActivityId.ToString();
                try
                {
                    var fitBytes = await garmin.DownloadOriginalFitAsync(idStr, ct);
                    var parsed = fitParser.Parse(fitBytes, hrProfile);

                    string? fitStoragePath = null;
                    if (!skipFitStorage && fitStorage.IsConfigured)
                    {
                        fitStoragePath = await fitStorage.UploadFitAsync(idStr, parsed.StartedAt, fitBytes, ct);
                    }

                    await repository.PersistActivityAsync(idStr, item.Name, parsed, defaultGearId, fitStoragePath, ct);
                    imported++;
                }
                catch (Exception ex)
                {
                    failed++;
                    logger.LogError(ex, "Backfill failed for Garmin activity {ActivityId}", idStr);
                    errors.Add($"{idStr}: {ex.Message}");
                }
            }

            var loadDays = imported > 0
                ? await repository.RecalculateTrainingLoadAsync(ct)
                : 0;

            await repository.RecordSyncSuccessAsync(ct);

            var remaining = Math.Max(0, missing.Count - imported);
            var hasMore = remaining > failed;

            return new BackfillBatchResult(
                TotalGarminActivities: allRunning.Count,
                AlreadyImported: existingIds.Count,
                ImportedInBatch: imported,
                FailedInBatch: failed,
                Remaining: remaining,
                TrainingLoadDaysRecalculated: loadDays,
                HasMore: hasMore,
                Errors: errors,
                CompletedAt: DateTimeOffset.UtcNow);
        }
        catch (Exception ex)
        {
            await repository.RecordSyncErrorAsync(ex.Message, ct);
            throw;
        }
    }

    public async Task<HealthBackfillResult> RunHealthBackfillAsync(
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken ct = default)
    {
        if (!garmin.IsConfigured)
        {
            return new HealthBackfillResult(
                startDate, endDate, 0, DateTimeOffset.UtcNow,
                "GARMIN_PERSONAL_API_KEY is not configured yet.");
        }

        if (endDate < startDate)
        {
            throw new ArgumentException("endDate must be on or after startDate.");
        }

        // Garmin daily summaries, HRV and VO2 max endpoints cap range calls at 1 year.
        if (endDate.DayNumber - startDate.DayNumber > 365)
        {
            throw new ArgumentException("Health backfill range cannot exceed 366 inclusive days per call.");
        }

        var healthRecords = await garmin.GetDailyHealthRangeAsync(startDate, endDate, ct);
        var updated = 0;

        foreach (var record in healthRecords)
        {
            await repository.UpsertDailyHealthAsync(record.Health, record.RawPayloadJson, ct);
            updated++;
        }

        return new HealthBackfillResult(startDate, endDate, updated, DateTimeOffset.UtcNow);
    }

    private async Task<AthleteHeartRateProfile?> ResolveHeartRateProfileAsync(CancellationToken ct)
    {
        try
        {
            var remote = await garmin.GetHeartRateZonesAsync(ct);
            if (remote is not null)
            {
                await repository.UpsertAthleteHeartRateProfileAsync(remote, ct);
                return remote;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not refresh Garmin heart rate zones; falling back to stored profile.");
        }

        return await repository.GetAthleteHeartRateProfileAsync(ct);
    }
}
