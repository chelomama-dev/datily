using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Datily.Application.Abstractions;
using Datily.Application.Options;
using Datily.Domain.Models;
using Microsoft.Extensions.Logging;

namespace Datily.Infrastructure.Garmin;

public sealed class GarminPersonalApiClient(
    HttpClient http,
    DatilyOptions options,
    ILogger<GarminPersonalApiClient> logger) : IGarminPersonalApiClient
{
    private const string TokenEndpoint =
        "https://personal.connectapi.garmin.com/personalapitoken-service/personal-api/personal-api-key/token";
    private const string BaseApiUrl = "https://personal.connectapi.garmin.com";
    private const int MaxSleepRangeDays = 31;

    private string? _cachedAccessToken;
    private DateTimeOffset _tokenExpiresAt = DateTimeOffset.MinValue;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.GarminPersonalApiKey);

    public async Task<(string AccessToken, DateTimeOffset ExpiresAt)> GetAccessTokenAsync(CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(_cachedAccessToken) && _tokenExpiresAt > DateTimeOffset.UtcNow.AddMinutes(10))
        {
            return (_cachedAccessToken, _tokenExpiresAt);
        }

        if (!IsConfigured)
        {
            throw new InvalidOperationException("GARMIN_PERSONAL_API_KEY is not configured.");
        }

        using var res = await SendWithRetryAsync(() =>
        {
            var req = new HttpRequestMessage(HttpMethod.Post, TokenEndpoint);
            req.Headers.TryAddWithoutValidation("Authorization", $"ApiKey {options.GarminPersonalApiKey}");
            return req;
        }, ct);
        res.EnsureSuccessStatusCode();

        // Garmin returns the JWT as text/plain, not JSON.
        var token = (await res.Content.ReadAsStringAsync(ct)).Trim();
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new InvalidOperationException("Garmin token response was empty.");
        }

        _cachedAccessToken = token;
        _tokenExpiresAt = TryReadJwtExpiry(token) ?? DateTimeOffset.UtcNow.AddHours(24);
        return (_cachedAccessToken, _tokenExpiresAt);
    }

    public async Task<IReadOnlyList<GarminActivitySummary>> GetActivitiesAsync(
        int start = 0,
        int limit = 20,
        string? activityType = null,
        CancellationToken ct = default)
    {
        var clampedLimit = Math.Clamp(limit, 1, 200);
        var url = $"{BaseApiUrl}/activitylist-service/activities/search/activities?start={Math.Max(0, start)}&limit={clampedLimit}";
        if (!string.IsNullOrWhiteSpace(activityType))
        {
            url += $"&activityType={Uri.EscapeDataString(activityType)}";
        }

        var json = await GetJsonAsync(url, ct);
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        var items = JsonSerializer.Deserialize<List<GarminActivityListItem>>(json) ?? [];

        return items
            .Select(i => new GarminActivitySummary(
                i.ActivityId,
                i.ActivityName ?? "Running",
                i.ActivityType?.TypeKey ?? string.Empty))
            .ToList();
    }

    public async Task<IReadOnlyList<GarminActivitySummary>> GetAllActivitiesAsync(
        string? activityType = null,
        CancellationToken ct = default)
    {
        const int pageSize = 200;
        var all = new List<GarminActivitySummary>();
        var start = 0;

        while (true)
        {
            var page = await GetActivitiesAsync(start, pageSize, activityType, ct);
            if (page.Count == 0) break;

            all.AddRange(page);
            if (page.Count < pageSize) break;
            start += pageSize;
        }

        return all;
    }

    public async Task<AthleteHeartRateProfile?> GetHeartRateZonesAsync(CancellationToken ct = default)
    {
        var url = $"{BaseApiUrl}/biometric-service/heartRateZones/v2";
        var json = await TryGetJsonAsync(url, "heart rate zones", ct);
        if (string.IsNullOrWhiteSpace(json)) return null;

        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;

        JsonElement? running = null;
        JsonElement? fallback = null;

        foreach (var item in doc.RootElement.EnumerateArray())
        {
            var maxHr = TryGetInt(item, "maxHeartRateUsed");
            if (!maxHr.HasValue || maxHr.Value <= 0) continue;

            var sport = item.TryGetProperty("sport", out var s) && s.ValueKind == JsonValueKind.String
                ? s.GetString()
                : null;

            if (string.Equals(sport, "RUNNING", StringComparison.OrdinalIgnoreCase))
            {
                running = item;
                break;
            }

            if (fallback is null || string.Equals(sport, "DEFAULT", StringComparison.OrdinalIgnoreCase))
            {
                fallback = item;
            }
        }

        var chosen = running ?? fallback;
        if (chosen is null) return null;

        var elem = chosen.Value;
        var resolvedMaxHr = TryGetInt(elem, "maxHeartRateUsed") ?? 0;
        // Garmin returns 0 for restingHeartRateUsed when trainingMethod is HR_MAX.
        var rawRestingHr = TryGetInt(elem, "restingHeartRateUsed");
        var resolvedRestingHr = rawRestingHr is > 0 ? rawRestingHr.Value : options.AthleteRestingHr;
        if (resolvedMaxHr <= resolvedRestingHr) return null;

        return new AthleteHeartRateProfile(
            RestingHr: resolvedRestingHr,
            MaxHr: resolvedMaxHr,
            LactateThresholdHr: TryGetInt(elem, "lactateThresholdHeartRateUsed"),
            Zone1Floor: TryGetInt(elem, "zone1Floor"),
            Zone2Floor: TryGetInt(elem, "zone2Floor"),
            Zone3Floor: TryGetInt(elem, "zone3Floor"),
            Zone4Floor: TryGetInt(elem, "zone4Floor"),
            Zone5Floor: TryGetInt(elem, "zone5Floor"),
            TrainingMethod: elem.TryGetProperty("trainingMethod", out var tm) && tm.ValueKind == JsonValueKind.String ? tm.GetString() : null,
            Sport: elem.TryGetProperty("sport", out var sp) && sp.ValueKind == JsonValueKind.String ? sp.GetString() ?? "RUNNING" : "RUNNING");
    }

    public async Task<byte[]> DownloadOriginalFitAsync(string garminActivityId, CancellationToken ct = default)
    {
        var (token, _) = await GetAccessTokenAsync(ct);
        var url = $"{BaseApiUrl}/download-service/files/activity/{garminActivityId}";

        using var res = await SendWithRetryAsync(() =>
        {
            var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return req;
        }, ct);
        res.EnsureSuccessStatusCode();

        var bytes = await res.Content.ReadAsByteArrayAsync(ct);
        // Garmin wraps original .FIT files in a single-entry ZIP archive; unwrap if needed.
        if (bytes.Length >= 4 && bytes[0] == 0x50 && bytes[1] == 0x4B)
        {
            using var zipStream = new MemoryStream(bytes);
            using var archive = new ZipArchive(zipStream, ZipArchiveMode.Read);
            var fitEntry = archive.Entries.FirstOrDefault(e => e.FullName.EndsWith(".fit", StringComparison.OrdinalIgnoreCase))
                ?? archive.Entries.First();
            using var entryStream = fitEntry.Open();
            using var ms = new MemoryStream();
            await entryStream.CopyToAsync(ms, ct);
            return ms.ToArray();
        }

        return bytes;
    }

    public async Task<IReadOnlyList<GarminDailyHealthRecord>> GetDailyHealthRangeAsync(
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken ct = default)
    {
        if (endDate < startDate)
        {
            return [];
        }

        var byDate = new Dictionary<DateOnly, MutableDailyHealth>();
        var startStr = startDate.ToString("yyyy-MM-dd");
        var endStr = endDate.ToString("yyyy-MM-dd");

        await MergeDailySummariesAsync(byDate, startStr, endStr, ct);
        await MergeDailySleepAsync(byDate, startDate, endDate, ct);
        await MergeDailyHrvAsync(byDate, startStr, endStr, ct);
        await MergeDailyVo2MaxAsync(byDate, startStr, endStr, ct);

        return byDate.OrderBy(kv => kv.Key)
            .Select(kv => kv.Value.ToRecord(kv.Key))
            .ToList();
    }

    private async Task MergeDailySummariesAsync(
        Dictionary<DateOnly, MutableDailyHealth> byDate,
        string startStr,
        string endStr,
        CancellationToken ct)
    {
        var url = $"{BaseApiUrl}/usersummary-service/v2/dailysummaries?startDate={startStr}&endDate={endStr}";
        var json = await TryGetJsonAsync(url, "daily summaries", ct);
        if (string.IsNullOrWhiteSpace(json)) return;

        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var item in data.EnumerateArray())
        {
            if (!TryGetDate(item, "calendarDate", out var day)) continue;
            var entry = GetOrCreate(byDate, day);

            if (item.TryGetProperty("heartRate", out var hr) && hr.ValueKind == JsonValueKind.Object)
            {
                entry.RestingHr = TryGetInt(hr, "restingValue") ?? entry.RestingHr;
            }

            if (item.TryGetProperty("bodyBattery", out var bb) && bb.ValueKind == JsonValueKind.Object)
            {
                entry.BodyBatteryMax = TryGetInt(bb, "maxValue") ?? entry.BodyBatteryMax;
                entry.BodyBatteryMin = TryGetInt(bb, "minValue") ?? entry.BodyBatteryMin;
            }

            if (item.TryGetProperty("stress", out var stress) && stress.ValueKind == JsonValueKind.Object)
            {
                entry.StressAvg = TryGetInt(stress, "avgLevel") ?? entry.StressAvg;
            }

            if (item.TryGetProperty("movement", out var movement) && movement.ValueKind == JsonValueKind.Object &&
                movement.TryGetProperty("steps", out var steps) && steps.ValueKind == JsonValueKind.Object)
            {
                entry.Steps = TryGetInt(steps, "value") ?? entry.Steps;
            }

            entry.RawSummaryJson = item.GetRawText();
        }
    }

    private async Task MergeDailySleepAsync(
        Dictionary<DateOnly, MutableDailyHealth> byDate,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken ct)
    {
        // Garmin's sleep range endpoint caps windows at 31 inclusive days.
        for (var chunkStart = startDate; chunkStart <= endDate; chunkStart = chunkStart.AddDays(MaxSleepRangeDays))
        {
            var chunkEnd = chunkStart.AddDays(MaxSleepRangeDays - 1);
            if (chunkEnd > endDate) chunkEnd = endDate;

            var url = $"{BaseApiUrl}/sleep-service/sleep/dailySleepSummariesByDate?startDate={chunkStart:yyyy-MM-dd}&endDate={chunkEnd:yyyy-MM-dd}";
            var json = await TryGetJsonAsync(url, "daily sleep", ct);
            if (string.IsNullOrWhiteSpace(json)) continue;

            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) continue;

            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (!TryGetDate(item, "calendarDate", out var day)) continue;
                var entry = GetOrCreate(byDate, day);

                entry.SleepSeconds = TryGetInt(item, "sleepTimeSeconds") ?? entry.SleepSeconds;
                entry.SleepDeepSeconds = TryGetInt(item, "deepSleepSeconds") ?? entry.SleepDeepSeconds;
                entry.SleepLightSeconds = TryGetInt(item, "lightSleepSeconds") ?? entry.SleepLightSeconds;
                entry.SleepRemSeconds = TryGetInt(item, "remSleepSeconds") ?? entry.SleepRemSeconds;
                entry.SleepAwakeSeconds = TryGetInt(item, "awakeSleepSeconds") ?? entry.SleepAwakeSeconds;

                if (item.TryGetProperty("sleepScores", out var scores) && scores.ValueKind == JsonValueKind.Object &&
                    scores.TryGetProperty("overall", out var overall) && overall.ValueKind == JsonValueKind.Object)
                {
                    entry.SleepScore = TryGetInt(overall, "value") ?? entry.SleepScore;
                }
            }
        }
    }

    private async Task MergeDailyHrvAsync(
        Dictionary<DateOnly, MutableDailyHealth> byDate,
        string startStr,
        string endStr,
        CancellationToken ct)
    {
        var url = $"{BaseApiUrl}/hrv-service/hrv/daily/{startStr}/{endStr}";
        var json = await TryGetJsonAsync(url, "daily HRV", ct);
        if (string.IsNullOrWhiteSpace(json)) return;

        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("hrvSummaries", out var summaries) || summaries.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var item in summaries.EnumerateArray())
        {
            if (!TryGetDate(item, "calendarDate", out var day)) continue;
            var entry = GetOrCreate(byDate, day);

            entry.HrvAvgMs = TryGetDouble(item, "lastNightAvg")
                ?? TryGetDouble(item, "weeklyAvg")
                ?? entry.HrvAvgMs;

            if (item.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.String)
            {
                entry.HrvStatus = status.GetString() ?? entry.HrvStatus;
            }
        }
    }

    private async Task MergeDailyVo2MaxAsync(
        Dictionary<DateOnly, MutableDailyHealth> byDate,
        string startStr,
        string endStr,
        CancellationToken ct)
    {
        var url = $"{BaseApiUrl}/metrics-service/metrics/maxmet/daily/{startStr}/{endStr}";
        var json = await TryGetJsonAsync(url, "daily VO2 max", ct);
        if (string.IsNullOrWhiteSpace(json)) return;

        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return;

        foreach (var item in doc.RootElement.EnumerateArray())
        {
            if (!item.TryGetProperty("generic", out var generic) || generic.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            if (!TryGetDate(generic, "calendarDate", out var day)) continue;
            var entry = GetOrCreate(byDate, day);

            entry.Vo2Max = TryGetDouble(generic, "vo2MaxPreciseValue")
                ?? TryGetDouble(generic, "vo2MaxValue")
                ?? entry.Vo2Max;
        }
    }

    private async Task<string?> TryGetJsonAsync(string url, string label, CancellationToken ct)
    {
        try
        {
            return await GetJsonAsync(url, ct);
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "Could not fetch Garmin {Label} from {Url}", label, url);
            return null;
        }
    }

    private async Task<string?> GetJsonAsync(string url, CancellationToken ct)
    {
        var (token, _) = await GetAccessTokenAsync(ct);

        using var res = await SendWithRetryAsync(() =>
        {
            var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return req;
        }, ct);

        if (res.StatusCode == HttpStatusCode.NoContent)
        {
            return null;
        }

        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadAsStringAsync(ct);
        return string.IsNullOrWhiteSpace(body) ? null : body;
    }

    private async Task<HttpResponseMessage> SendWithRetryAsync(Func<HttpRequestMessage> requestFactory, CancellationToken ct)
    {
        const int maxRetries = 3;

        for (var attempt = 1; attempt <= maxRetries; attempt++)
        {
            using var request = requestFactory();
            var response = await http.SendAsync(request, ct);
            if (response.StatusCode != HttpStatusCode.TooManyRequests && (int)response.StatusCode < 500)
            {
                return response;
            }

            var delay = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(Math.Pow(2, attempt));
            response.Dispose();
            logger.LogWarning("Garmin API throttled/errored (attempt {Attempt}). Backing off {Delay}s.", attempt, delay.TotalSeconds);
            await Task.Delay(delay, ct);
        }

        using var finalRequest = requestFactory();
        return await http.SendAsync(finalRequest, ct);
    }

    private static DateTimeOffset? TryReadJwtExpiry(string jwt)
    {
        var parts = jwt.Split('.');
        if (parts.Length < 2) return null;

        try
        {
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
            var bytes = Convert.FromBase64String(payload);
            using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(bytes));
            if (doc.RootElement.TryGetProperty("exp", out var exp) && exp.TryGetInt64(out var unixSeconds))
            {
                return DateTimeOffset.FromUnixTimeSeconds(unixSeconds);
            }
        }
        catch (Exception)
        {
            // Fall back to the default 24h lifetime if the token payload cannot be decoded.
        }

        return null;
    }

    private static MutableDailyHealth GetOrCreate(Dictionary<DateOnly, MutableDailyHealth> map, DateOnly day)
    {
        if (!map.TryGetValue(day, out var entry))
        {
            entry = new MutableDailyHealth();
            map[day] = entry;
        }

        return entry;
    }

    private static bool TryGetDate(JsonElement element, string property, out DateOnly date)
    {
        date = default;
        return element.TryGetProperty(property, out var v)
            && v.ValueKind == JsonValueKind.String
            && DateOnly.TryParse(v.GetString(), out date);
    }

    private static int? TryGetInt(JsonElement element, string property) =>
        element.TryGetProperty(property, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n)
            ? n
            : null;

    private static double? TryGetDouble(JsonElement element, string property) =>
        element.TryGetProperty(property, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var n)
            ? n
            : null;

    private sealed class MutableDailyHealth
    {
        public int? RestingHr { get; set; }
        public double? HrvAvgMs { get; set; }
        public string? HrvStatus { get; set; }
        public int? SleepSeconds { get; set; }
        public int? SleepDeepSeconds { get; set; }
        public int? SleepLightSeconds { get; set; }
        public int? SleepRemSeconds { get; set; }
        public int? SleepAwakeSeconds { get; set; }
        public int? SleepScore { get; set; }
        public int? BodyBatteryMax { get; set; }
        public int? BodyBatteryMin { get; set; }
        public int? StressAvg { get; set; }
        public int? Steps { get; set; }
        public double? Vo2Max { get; set; }
        public string? RawSummaryJson { get; set; }

        public GarminDailyHealthRecord ToRecord(DateOnly date) => new(
            new DailyHealth(
                Date: date,
                RestingHr: RestingHr,
                HrvAvgMs: HrvAvgMs,
                HrvStatus: HrvStatus,
                SleepSeconds: SleepSeconds,
                SleepDeepSeconds: SleepDeepSeconds,
                SleepLightSeconds: SleepLightSeconds,
                SleepRemSeconds: SleepRemSeconds,
                SleepAwakeSeconds: SleepAwakeSeconds,
                SleepScore: SleepScore,
                BodyBatteryMax: BodyBatteryMax,
                BodyBatteryMin: BodyBatteryMin,
                StressAvg: StressAvg,
                Steps: Steps,
                Vo2Max: Vo2Max,
                WeightKg: null),
            RawSummaryJson);
    }

    private sealed class GarminActivityListItem
    {
        [JsonPropertyName("activityId")]
        public long ActivityId { get; set; }

        [JsonPropertyName("activityName")]
        public string? ActivityName { get; set; }

        [JsonPropertyName("activityType")]
        public GarminActivityType? ActivityType { get; set; }
    }

    private sealed class GarminActivityType
    {
        [JsonPropertyName("typeKey")]
        public string? TypeKey { get; set; }
    }
}
