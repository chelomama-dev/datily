using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Datily.Application.Abstractions;
using Datily.Application.Options;
using Microsoft.Extensions.Logging;

namespace Datily.Infrastructure.Storage;

public sealed class SupabaseFitStorageService(
    HttpClient httpClient,
    DatilyOptions options,
    ILogger<SupabaseFitStorageService> logger) : IFitStorageService
{
    private readonly SemaphoreSlim _bucketGate = new(1, 1);
    private volatile bool _bucketEnsured;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(options.SupabaseUrl) &&
        !string.IsNullOrWhiteSpace(options.SupabaseServiceRoleKey);

    public async Task<string?> UploadFitAsync(
        string garminActivityId,
        DateTimeOffset startedAt,
        byte[] fitBytes,
        CancellationToken ct = default)
    {
        if (!IsConfigured || fitBytes.Length == 0)
        {
            return null;
        }

        try
        {
            await EnsureBucketExistsAsync(ct);

            var baseUrl = options.SupabaseUrl!.TrimEnd('/');
            var bucket = options.SupabaseFitBucket;
            var objectPath = $"{startedAt.UtcDateTime:yyyy}/{startedAt.UtcDateTime:MM}/{garminActivityId}.fit";
            var uploadUrl = $"{baseUrl}/storage/v1/object/{Uri.EscapeDataString(bucket)}/{objectPath}";

            using var request = new HttpRequestMessage(HttpMethod.Post, uploadUrl)
            {
                Content = new ByteArrayContent(fitBytes)
            };
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            AddAuthHeaders(request);
            request.Headers.Add("x-upsert", "true");

            using var response = await httpClient.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(ct);
                logger.LogWarning(
                    "Failed to upload FIT for activity {ActivityId} to Supabase Storage ({Status}): {Body}",
                    garminActivityId, (int)response.StatusCode, body);
                return null;
            }

            return $"{bucket}/{objectPath}";
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Error uploading FIT for activity {ActivityId} to Supabase Storage", garminActivityId);
            return null;
        }
    }

    private async Task EnsureBucketExistsAsync(CancellationToken ct)
    {
        if (_bucketEnsured)
        {
            return;
        }

        await _bucketGate.WaitAsync(ct);
        try
        {
            if (_bucketEnsured)
            {
                return;
            }

            var baseUrl = options.SupabaseUrl!.TrimEnd('/');
            var bucket = options.SupabaseFitBucket;

            using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/storage/v1/bucket")
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(new { id = bucket, name = bucket, @public = false }),
                    Encoding.UTF8,
                    "application/json")
            };
            AddAuthHeaders(request);

            using var response = await httpClient.SendAsync(request, ct);
            if (response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.Conflict)
            {
                _bucketEnsured = true;
                return;
            }

            var body = await response.Content.ReadAsStringAsync(ct);
            // Supabase Storage returns 400 with "Duplicate" / "already exists" on some versions when the bucket exists.
            if (body.Contains("already exists", StringComparison.OrdinalIgnoreCase) ||
                body.Contains("Duplicate", StringComparison.OrdinalIgnoreCase))
            {
                _bucketEnsured = true;
                return;
            }

            logger.LogWarning(
                "Could not auto-create Supabase Storage bucket {Bucket} ({Status}): {Body}",
                bucket, (int)response.StatusCode, body);
        }
        finally
        {
            _bucketGate.Release();
        }
    }

    private void AddAuthHeaders(HttpRequestMessage request)
    {
        var key = options.SupabaseServiceRoleKey!;
        request.Headers.Add("apikey", key);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
    }
}
