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
                    var parsed = fitParser.Parse(fitBytes);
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
}
