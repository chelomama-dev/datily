using Datily.Application.Options;
using Datily.Domain.Models;

namespace Datily.Application.Services;

public sealed class RunningAnalyticsService(DatilyOptions options)
{
    private const int AltitudeSmoothingRadius = 5;
    private const double MinGapSegmentMeters = 15.0;
    private const double RiegelExponent = 1.06;

    private static readonly (string Name, double Meters)[] StandardDistances =
    [
        ("400m", 400),
        ("1K", 1000),
        ("5K", 5000),
        ("10K", 10000),
        ("Half Marathon", 21097.5),
        ("Marathon", 42195)
    ];

    public double? ComputeTrimp(
        double durationMinutes,
        int? avgHr,
        List<int?> hrStream,
        AthleteHeartRateProfile? hrProfile = null)
    {
        if (durationMinutes <= 0) return null;

        var rhr = hrProfile is { RestingHr: > 0 } ? hrProfile.RestingHr : options.AthleteRestingHr;
        var mhr = hrProfile is { MaxHr: > 0 } ? hrProfile.MaxHr : options.AthleteMaxHr;
        if (mhr <= rhr) return null;

        var validHrs = hrStream.Where(h => h.HasValue && h.Value > 0).Select(h => h!.Value).ToList();
        var effectiveAvgHr = validHrs.Count > 0 ? validHrs.Average() : (avgHr ?? 0);
        if (effectiveAvgHr <= rhr) return null;

        var hrr = Math.Clamp((effectiveAvgHr - rhr) / (mhr - rhr), 0.0, 1.0);
        var trimp = durationMinutes * hrr * 0.64 * Math.Exp(1.92 * hrr);
        return Math.Round(trimp, 1);
    }

    public PrimaryHrZoneSummary? ComputePrimaryHrZone(
        ActivityStreamData streams,
        AthleteHeartRateProfile? hrProfile = null)
    {
        if (streams.SampleCount < 2 || streams.HeartRate.Count < 2) return null;

        var z2 = hrProfile?.Zone2Floor ?? 125;
        var z3 = hrProfile?.Zone3Floor ?? 145;
        var z4 = hrProfile?.Zone4Floor ?? 165;
        var z5 = hrProfile?.Zone5Floor ?? 180;

        Span<int> zoneSeconds = stackalloc int[5];
        var totalSeconds = 0;
        var count = Math.Min(streams.SampleCount, Math.Min(streams.HeartRate.Count, streams.Timestamps.Count));

        for (var i = 1; i < count; i++)
        {
            var hr = streams.HeartRate[i];
            var dt = Math.Clamp(streams.Timestamps[i] - streams.Timestamps[i - 1], 0, 15);
            if (!hr.HasValue || hr.Value <= 0 || dt <= 0) continue;

            var zoneIdx = hr.Value >= z5 ? 4
                : hr.Value >= z4 ? 3
                : hr.Value >= z3 ? 2
                : hr.Value >= z2 ? 1
                : 0;

            zoneSeconds[zoneIdx] += dt;
            totalSeconds += dt;
        }

        if (totalSeconds <= 0) return null;

        var bestIdx = 0;
        for (var i = 1; i < 5; i++)
        {
            if (zoneSeconds[i] > zoneSeconds[bestIdx])
            {
                bestIdx = i;
            }
        }

        var pct = Math.Round((zoneSeconds[bestIdx] / (double)totalSeconds) * 100.0, 1);
        return new PrimaryHrZoneSummary((short)(bestIdx + 1), zoneSeconds[bestIdx], pct);
    }

    public double? ComputeGradeAdjustedPace(ActivityStreamData streams)
    {
        if (streams.SampleCount < 10) return null;

        var smoothedAltitude = SmoothAltitude(streams.Altitude, AltitudeSmoothingRadius);

        double totalEquivalentMeters = 0;
        double totalMovingSeconds = 0;

        double segDistance = 0;
        double segSeconds = 0;
        double? segStartAlt = null;
        double? segLastAlt = null;

        void FlushSegment(double minDistance)
        {
            if (segDistance >= minDistance && segSeconds > 0)
            {
                var grade = (segStartAlt.HasValue && segLastAlt.HasValue)
                    ? Math.Clamp((segLastAlt.Value - segStartAlt.Value) / segDistance, -0.35, 0.35)
                    : 0.0;

                // Minetti et al. (2002) energy cost of running on gradients (J / kg / m).
                var cost = 155.4 * Math.Pow(grade, 5)
                         - 30.4 * Math.Pow(grade, 4)
                         - 43.3 * Math.Pow(grade, 3)
                         + 46.3 * Math.Pow(grade, 2)
                         + 19.5 * grade
                         + 3.6;
                var factor = Math.Clamp(cost / 3.6, 0.6, 3.0);

                totalEquivalentMeters += segDistance * factor;
                totalMovingSeconds += segSeconds;
            }

            segDistance = 0;
            segSeconds = 0;
            segStartAlt = null;
            segLastAlt = null;
        }

        for (var i = 1; i < streams.SampleCount; i++)
        {
            var dt = streams.Timestamps[i] - streams.Timestamps[i - 1];
            var d0 = streams.Distance[i - 1];
            var d1 = streams.Distance[i];

            if (dt <= 0 || dt > 15 || !d0.HasValue || !d1.HasValue)
            {
                FlushSegment(5.0);
                continue;
            }

            var dd = d1.Value - d0.Value;
            if (dd <= 0.3)
            {
                continue;
            }

            if (segDistance == 0)
            {
                segStartAlt = smoothedAltitude[i - 1];
            }

            segDistance += dd;
            segSeconds += dt;
            segLastAlt = smoothedAltitude[i];

            if (segDistance >= MinGapSegmentMeters)
            {
                FlushSegment(MinGapSegmentMeters);
            }
        }

        FlushSegment(5.0);

        if (totalEquivalentMeters < 100 || totalMovingSeconds < 30) return null;
        return Math.Round(totalMovingSeconds / (totalEquivalentMeters / 1000.0), 1);
    }

    public static double?[] SmoothAltitude(IReadOnlyList<double?> rawAltitude, int radius = AltitudeSmoothingRadius)
    {
        var n = rawAltitude.Count;
        var result = new double?[n];
        if (n == 0) return result;

        for (var i = 0; i < n; i++)
        {
            if (!rawAltitude[i].HasValue) continue;

            var start = Math.Max(0, i - radius);
            var end = Math.Min(n - 1, i + radius);
            double sum = 0;
            int count = 0;

            for (var j = start; j <= end; j++)
            {
                if (rawAltitude[j].HasValue)
                {
                    sum += rawAltitude[j]!.Value;
                    count++;
                }
            }

            result[i] = count > 0 ? sum / count : null;
        }

        return result;
    }

    public double? ComputeAerobicDecoupling(ActivityStreamData streams)
    {
        if (streams.SampleCount < 60) return null;

        var mid = streams.SampleCount / 2;
        var ef1 = ComputeEfficiencyFactor(streams, 0, mid);
        var ef2 = ComputeEfficiencyFactor(streams, mid, streams.SampleCount);

        if (!ef1.HasValue || !ef2.HasValue || ef1.Value <= 0) return null;
        return Math.Round(((ef1.Value - ef2.Value) / ef1.Value) * 100.0, 2);
    }

    private static double? ComputeEfficiencyFactor(ActivityStreamData s, int start, int end)
    {
        double speedSum = 0;
        double hrSum = 0;
        int count = 0;

        for (var i = start; i < end; i++)
        {
            var sp = s.Speed[i];
            var hr = s.HeartRate[i];
            if (sp.HasValue && sp.Value > 0.5 && hr.HasValue && hr.Value > 50)
            {
                speedSum += sp.Value;
                hrSum += hr.Value;
                count++;
            }
        }

        if (count < 20) return null;
        return (speedSum / count) / (hrSum / count);
    }

    public List<ActivityBestEffort> ComputeBestEfforts(ActivityStreamData streams, DateTimeOffset startedAt)
    {
        var results = new List<ActivityBestEffort>();
        if (streams.SampleCount < 10) return results;

        var totalDist = streams.Distance.LastOrDefault(d => d.HasValue) ?? 0;

        foreach (var (name, targetMeters) in StandardDistances)
        {
            if (totalDist < targetMeters) continue;

            double bestSeconds = double.MaxValue;
            int bestStart = -1;
            int bestEnd = -1;

            int left = 0;
            for (int right = 0; right < streams.SampleCount; right++)
            {
                var dRight = streams.Distance[right];
                if (!dRight.HasValue) continue;

                while (left < right)
                {
                    var dLeft = streams.Distance[left];
                    if (!dLeft.HasValue)
                    {
                        left++;
                        continue;
                    }

                    if (dRight.Value - dLeft.Value >= targetMeters)
                    {
                        var dt = streams.Timestamps[right] - streams.Timestamps[left];
                        if (dt > 0 && dt < bestSeconds)
                        {
                            bestSeconds = dt;
                            bestStart = left;
                            bestEnd = right;
                        }
                        left++;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            if (bestStart >= 0 && bestEnd > bestStart)
            {
                var hrs = streams.HeartRate
                    .Skip(bestStart)
                    .Take(bestEnd - bestStart + 1)
                    .Where(h => h.HasValue)
                    .Select(h => h!.Value)
                    .ToList();

                results.Add(new ActivityBestEffort(
                    name,
                    targetMeters,
                    bestSeconds,
                    hrs.Count > 0 ? (int)Math.Round(hrs.Average()) : null,
                    startedAt.AddSeconds(streams.Timestamps[bestEnd])
                ));
            }
        }

        return results;
    }

    public List<DailyTrainingLoad> ComputeTrainingLoadSeries(
        IReadOnlyDictionary<DateOnly, double> dailyTrimpByDay,
        DateOnly startDay,
        DateOnly endDay)
    {
        var results = new List<DailyTrainingLoad>();
        if (endDay < startDay) return results;

        double ctl = 0;
        double atl = 0;

        for (var day = startDay; day <= endDay; day = day.AddDays(1))
        {
            var dailyTrimp = dailyTrimpByDay.GetValueOrDefault(day, 0.0);
            ctl += (dailyTrimp - ctl) / 42.0;
            atl += (dailyTrimp - atl) / 7.0;
            var tsb = ctl - atl;

            results.Add(new DailyTrainingLoad(
                day,
                Math.Round(dailyTrimp, 1),
                Math.Round(ctl, 2),
                Math.Round(atl, 2),
                Math.Round(tsb, 2)));
        }

        return results;
    }

    public RacePrediction? EstimateRaceTime(
        double sourceDistanceMeters,
        double sourceSeconds,
        double targetDistanceMeters,
        string? sourceEffortName = null)
    {
        if (sourceDistanceMeters <= 0 || sourceSeconds <= 0 || targetDistanceMeters <= 0)
        {
            return null;
        }

        var estimated = sourceSeconds * Math.Pow(targetDistanceMeters / sourceDistanceMeters, RiegelExponent);
        var ratio = Math.Max(targetDistanceMeters / sourceDistanceMeters, sourceDistanceMeters / targetDistanceMeters);
        var spread = Math.Clamp(0.015 + 0.015 * Math.Log(ratio), 0.015, 0.06);

        var fast = Math.Round(estimated * (1.0 - spread), 1);
        var slow = Math.Round(estimated * (1.0 + spread), 1);
        var roundedEstimated = Math.Round(estimated, 1);
        var targetPace = Math.Round(roundedEstimated / (targetDistanceMeters / 1000.0), 1);

        return new RacePrediction(
            TargetDistanceMeters: targetDistanceMeters,
            EstimatedSeconds: roundedEstimated,
            FastSeconds: fast,
            SlowSeconds: slow,
            TargetPaceSecPerKm: targetPace,
            SourceEffortName: sourceEffortName,
            SourceDistanceMeters: sourceDistanceMeters,
            SourceElapsedSeconds: sourceSeconds);
    }

    public RaceGoalProgress EvaluateRaceGoal(
        RaceGoalSummary goal,
        IReadOnlyList<ActivityBestEffort> recentBestEfforts,
        DateOnly today,
        LinkedActivitySummary? linkedActivity = null)
    {
        var daysRemaining = goal.RaceDate.DayNumber - today.DayNumber;
        var targetPace = goal.DistanceMeters > 0
            ? Math.Round(goal.TargetTimeSeconds / (goal.DistanceMeters / 1000.0), 1)
            : 0.0;

        // Prefer longer efforts (>= min(5K, half the goal distance)) so short sprints don't distort long-distance estimates.
        var preferredMinMeters = Math.Min(5000.0, goal.DistanceMeters * 0.5);
        var preferred = recentBestEfforts
            .Where(e => e.DistanceMeters >= preferredMinMeters && e.ElapsedSeconds > 0)
            .ToList();

        var candidates = preferred.Count > 0
            ? preferred
            : recentBestEfforts.Where(e => e.DistanceMeters >= 1000.0 && e.ElapsedSeconds > 0).ToList();

        RacePrediction? bestPrediction = null;
        foreach (var effort in candidates)
        {
            var prediction = EstimateRaceTime(effort.DistanceMeters, effort.ElapsedSeconds, goal.DistanceMeters, effort.EffortName);
            if (prediction is not null && (bestPrediction is null || prediction.EstimatedSeconds < bestPrediction.EstimatedSeconds))
            {
                bestPrediction = prediction;
            }
        }

        double? gapSeconds = bestPrediction is not null
            ? Math.Round(bestPrediction.EstimatedSeconds - goal.TargetTimeSeconds, 1)
            : null;
        double? gapSecPerKm = gapSeconds.HasValue && goal.DistanceMeters > 0
            ? Math.Round(gapSeconds.Value / (goal.DistanceMeters / 1000.0), 1)
            : null;

        double? linkedTimeGapSeconds = null;
        double? linkedPaceGapSecPerKm = null;
        if (linkedActivity is not null)
        {
            linkedTimeGapSeconds = linkedActivity.MovingSeconds - goal.TargetTimeSeconds;
            // Compute actual pace against the official goal distance (GPS tracks typically measure slightly longer).
            var actualPaceForGoalDistance = goal.DistanceMeters > 0
                ? Math.Round(linkedActivity.MovingSeconds / (goal.DistanceMeters / 1000.0), 1)
                : (double?)null;
            if (actualPaceForGoalDistance.HasValue && targetPace > 0)
            {
                linkedPaceGapSecPerKm = Math.Round(actualPaceForGoalDistance.Value - targetPace, 1);
            }
        }

        return new RaceGoalProgress(
            Goal: goal,
            DaysRemaining: daysRemaining,
            TargetPaceSecPerKm: targetPace,
            CurrentEstimate: bestPrediction,
            GapSeconds: gapSeconds,
            GapSecPerKm: gapSecPerKm,
            LinkedActivity: linkedActivity,
            LinkedTimeGapSeconds: linkedTimeGapSeconds,
            LinkedPaceGapSecPerKm: linkedPaceGapSecPerKm);
    }
}
