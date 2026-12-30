using Datily.Application.Options;
using Datily.Domain.Models;

namespace Datily.Application.Services;

public sealed class RunningAnalyticsService(DatilyOptions options)
{
    private static readonly (string Name, double Meters)[] StandardDistances =
    [
        ("400m", 400),
        ("1K", 1000),
        ("5K", 5000),
        ("10K", 10000),
        ("Half Marathon", 21097.5),
        ("Marathon", 42195)
    ];

    public double? ComputeTrimp(double durationMinutes, int? avgHr, List<int?> hrStream)
    {
        var rhr = options.AthleteRestingHr;
        var mhr = options.AthleteMaxHr;
        if (mhr <= rhr) return null;

        var validHrs = hrStream.Where(h => h.HasValue && h.Value > 0).Select(h => h!.Value).ToList();
        var effectiveAvgHr = validHrs.Count > 0 ? validHrs.Average() : (avgHr ?? 0);
        if (effectiveAvgHr <= rhr) return null;

        var hrr = Math.Clamp((effectiveAvgHr - rhr) / (mhr - rhr), 0.0, 1.0);
        var trimp = durationMinutes * hrr * 0.64 * Math.Exp(1.92 * hrr);
        return Math.Round(trimp, 1);
    }

    public double? ComputeGradeAdjustedPace(ActivityStreamData streams)
    {
        if (streams.SampleCount < 10) return null;

        double totalEquivalentMeters = 0;
        double totalMovingSeconds = 0;

        for (var i = 1; i < streams.SampleCount; i++)
        {
            var dt = streams.Timestamps[i] - streams.Timestamps[i - 1];
            if (dt <= 0 || dt > 15) continue;

            var d0 = streams.Distance[i - 1];
            var d1 = streams.Distance[i];
            if (!d0.HasValue || !d1.HasValue) continue;

            var dd = d1.Value - d0.Value;
            if (dd <= 0.3) continue;

            var alt0 = streams.Altitude[i - 1];
            var alt1 = streams.Altitude[i];
            var grade = (alt0.HasValue && alt1.HasValue)
                ? Math.Clamp((alt1.Value - alt0.Value) / dd, -0.35, 0.35)
                : 0.0;

            var cost = 155.4 * Math.Pow(grade, 5)
                     - 30.4 * Math.Pow(grade, 4)
                     - 43.3 * Math.Pow(grade, 3)
                     + 46.3 * Math.Pow(grade, 2)
                     + 19.5 * grade
                     + 3.6;
            var factor = Math.Clamp(cost / 3.6, 0.6, 3.0);

            totalEquivalentMeters += dd * factor;
            totalMovingSeconds += dt;
        }

        if (totalEquivalentMeters < 100 || totalMovingSeconds < 30) return null;
        return Math.Round(totalMovingSeconds / (totalEquivalentMeters / 1000.0), 1);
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
}
