using Datily.Application.Abstractions;
using Datily.Application.Services;
using Datily.Domain.Models;
using Dynastream.Fit;
using SysDateTime = System.DateTime;

namespace Datily.Infrastructure.Garmin;

public sealed class FitFileParserService(RunningAnalyticsService analytics) : IFitFileParser
{
    private const double SemicirclesToDegrees = 180.0 / 2147483648.0;

    public ParsedFitActivity Parse(byte[] fitBytes, AthleteHeartRateProfile? hrProfile = null)
    {
        using var stream = new MemoryStream(fitBytes);
        var decoder = new Decode();
        var broadcaster = new MesgBroadcaster();

        SessionMesg? session = null;
        var records = new List<RecordMesg>();
        var laps = new List<LapMesg>();

        broadcaster.SessionMesgEvent += (_, e) => session ??= (SessionMesg)e.mesg;
        broadcaster.RecordMesgEvent += (_, e) => records.Add((RecordMesg)e.mesg);
        broadcaster.LapMesgEvent += (_, e) => laps.Add((LapMesg)e.mesg);

        decoder.MesgEvent += broadcaster.OnMesg;

        if (!decoder.IsFIT(stream))
        {
            throw new InvalidDataException("Provided bytes are not a valid Garmin .FIT file.");
        }

        stream.Position = 0;
        decoder.Read(stream);

        var startedAt = session?.GetStartTime()?.GetDateTime() is SysDateTime dt
            ? new DateTimeOffset(SysDateTime.SpecifyKind(dt, DateTimeKind.Utc))
            : records.FirstOrDefault()?.GetTimestamp()?.GetDateTime() is SysDateTime rdt
                ? new DateTimeOffset(SysDateTime.SpecifyKind(rdt, DateTimeKind.Utc))
                : DateTimeOffset.UtcNow;

        var streams = BuildStreams(records, startedAt);

        var distanceMeters = session?.GetTotalDistance() ?? streams.Distance.LastOrDefault(d => d.HasValue) ?? 0.0;
        var elapsedSeconds = (int)Math.Round(session?.GetTotalElapsedTime() ?? streams.Timestamps.LastOrDefault());
        var movingSeconds = (int)Math.Round(session?.GetTotalTimerTime() ?? elapsedSeconds);

        var avgPace = distanceMeters > 0 && movingSeconds > 0
            ? Math.Round(movingSeconds / (distanceMeters / 1000.0), 1)
            : (double?)null;

        var avgHr = session?.GetAvgHeartRate() is byte ahr ? (int?)ahr : null;
        var maxHr = session?.GetMaxHeartRate() is byte mhr ? (int?)mhr : null;
        var avgCadence = session?.GetAvgRunningCadence() is byte cad ? (int?)(cad * 2) : null;
        var avgPower = session?.GetAvgPower() is ushort pwr ? (int?)pwr : null;
        var calories = session?.GetTotalCalories() is ushort cal ? (int?)cal : null;

        var elevGain = session?.GetTotalAscent() is ushort asc ? (double?)asc : null;
        var elevLoss = session?.GetTotalDescent() is ushort desc ? (double?)desc : null;

        var gap = analytics.ComputeGradeAdjustedPace(streams);
        var trimp = analytics.ComputeTrimp(movingSeconds / 60.0, avgHr, streams.HeartRate, hrProfile);
        var decoupling = analytics.ComputeAerobicDecoupling(streams);
        var primaryHrZone = analytics.ComputePrimaryHrZone(streams, hrProfile);
        var bestEfforts = analytics.ComputeBestEfforts(streams, startedAt);

        var parsedLaps = laps.Select((lap, idx) =>
        {
            var lapDist = lap.GetTotalDistance() ?? 0.0;
            var lapTime = lap.GetTotalTimerTime() ?? lap.GetTotalElapsedTime() ?? 0.0;
            var lapPace = lapDist > 0 && lapTime > 0 ? Math.Round(lapTime / (lapDist / 1000.0), 1) : (double?)null;

            return new ActivityLap(
                idx + 1,
                lapDist,
                lapTime,
                lapPace,
                lap.GetAvgHeartRate() is byte lhr ? lhr : null,
                lap.GetMaxHeartRate() is byte lmhr ? lmhr : null,
                lap.GetAvgRunningCadence() is byte lcad ? lcad * 2 : null,
                lap.GetTotalAscent() is ushort lasc ? lasc : null
            );
        }).ToList();

        var sportType = session?.GetSport()?.ToString()?.ToLowerInvariant() ?? "running";

        return new ParsedFitActivity(
            SportType: sportType,
            StartedAt: startedAt,
            ElapsedSeconds: elapsedSeconds,
            MovingSeconds: movingSeconds,
            DistanceMeters: distanceMeters,
            ElevationGainMeters: elevGain,
            ElevationLossMeters: elevLoss,
            AvgPaceSecPerKm: avgPace,
            GapSecPerKm: gap,
            AvgHr: avgHr,
            MaxHr: maxHr,
            AvgCadence: avgCadence,
            AvgPowerWatts: avgPower,
            Calories: calories,
            Trimp: trimp,
            AerobicDecouplingPct: decoupling,
            PrimaryHrZone: primaryHrZone?.Zone,
            PrimaryHrZoneSeconds: primaryHrZone?.Seconds,
            PrimaryHrZonePct: primaryHrZone?.Pct,
            StartLat: streams.Lat.FirstOrDefault(v => v.HasValue),
            StartLon: streams.Lon.FirstOrDefault(v => v.HasValue),
            Streams: streams,
            Laps: parsedLaps,
            BestEfforts: bestEfforts
        );
    }

    private static ActivityStreamData BuildStreams(List<RecordMesg> records, DateTimeOffset startedAt)
    {
        var timestamps = new List<int>(records.Count);
        var lat = new List<double?>(records.Count);
        var lon = new List<double?>(records.Count);
        var altitude = new List<double?>(records.Count);
        var distance = new List<double?>(records.Count);
        var speed = new List<double?>(records.Count);
        var heartRate = new List<int?>(records.Count);
        var cadence = new List<int?>(records.Count);
        var power = new List<int?>(records.Count);

        foreach (var r in records)
        {
            var ts = r.GetTimestamp()?.GetDateTime();
            var relSec = ts.HasValue
                ? (int)Math.Max(0, Math.Round((new DateTimeOffset(SysDateTime.SpecifyKind(ts.Value, DateTimeKind.Utc)) - startedAt).TotalSeconds))
                : timestamps.Count;

            timestamps.Add(relSec);
            lat.Add(r.GetPositionLat() is int rawLat ? Math.Round(rawLat * SemicirclesToDegrees, 6) : null);
            lon.Add(r.GetPositionLong() is int rawLon ? Math.Round(rawLon * SemicirclesToDegrees, 6) : null);
            altitude.Add(r.GetEnhancedAltitude() ?? r.GetAltitude());
            distance.Add(r.GetDistance());
            speed.Add(r.GetEnhancedSpeed() ?? r.GetSpeed());
            heartRate.Add(r.GetHeartRate() is byte hr ? hr : null);
            cadence.Add(r.GetCadence() is byte c ? c * 2 : null);
            power.Add(r.GetPower() is ushort p ? p : null);
        }

        return new ActivityStreamData(
            records.Count,
            timestamps,
            lat,
            lon,
            altitude,
            distance,
            speed,
            heartRate,
            cadence,
            power
        );
    }
}
