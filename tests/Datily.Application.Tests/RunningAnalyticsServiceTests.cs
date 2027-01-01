using Datily.Application.Options;
using Datily.Application.Services;
using Datily.Domain.Models;
using Xunit;

namespace Datily.Application.Tests;

public sealed class RunningAnalyticsServiceTests
{
    private static RunningAnalyticsService CreateService(int restingHr = 50, int maxHr = 190) =>
        new(new DatilyOptions { AthleteRestingHr = restingHr, AthleteMaxHr = maxHr });

    [Fact]
    public void ComputeTrimp_UsesGarminHeartRateProfile_WhenProvided()
    {
        var sut = CreateService(restingHr: 50, maxHr: 190);
        var hrStream = Enumerable.Repeat((int?)155, 100).ToList();

        var withDefaults = sut.ComputeTrimp(45, 155, hrStream);
        var withGarminProfile = sut.ComputeTrimp(
            45,
            155,
            hrStream,
            new AthleteHeartRateProfile(RestingHr: 42, MaxHr: 198, LactateThresholdHr: 175, 110, 130, 150, 168, 182, "LTHR"));

        Assert.NotNull(withDefaults);
        Assert.NotNull(withGarminProfile);
        // Same 155 bpm represents a lower HRR on a 42-198 athlete than on a 50-190 athlete.
        Assert.True(withGarminProfile!.Value < withDefaults!.Value);
    }

    [Fact]
    public void ComputeTrimp_ReturnsNull_WhenHrBelowRestingOrZeroDuration()
    {
        var sut = CreateService(restingHr: 50, maxHr: 190);

        Assert.Null(sut.ComputeTrimp(0, 150, []));
        Assert.Null(sut.ComputeTrimp(30, 48, []));
    }

    [Fact]
    public void ComputeGradeAdjustedPace_MatchesActualPace_OnFlatTerrain()
    {
        var sut = CreateService();
        // 4 m/s = 250 sec/km (4:10 /km) for 200 seconds = 800m flat
        var streams = BuildConstantRunStream(samples: 200, speedMps: 4.0, altitudeAt: _ => 100.0);

        var gap = sut.ComputeGradeAdjustedPace(streams);

        Assert.NotNull(gap);
        Assert.InRange(gap!.Value, 249.5, 250.5);
    }

    [Fact]
    public void ComputeGradeAdjustedPace_SmoothsAltitudeNoise_OnFlatTerrain()
    {
        var sut = CreateService();
        // Flat run with +/-2m alternating GPS/barometer jitter every second
        var streams = BuildConstantRunStream(
            samples: 200,
            speedMps: 4.0,
            altitudeAt: i => 100.0 + (i % 2 == 0 ? 2.0 : -2.0));

        var gap = sut.ComputeGradeAdjustedPace(streams);

        Assert.NotNull(gap);
        // With smoothing + 15m segments, alternating noise should stay close to true flat 250 s/km
        Assert.InRange(gap!.Value, 248.0, 252.0);
    }

    [Fact]
    public void ComputeGradeAdjustedPace_IsFasterThanRawPace_OnSteadyUphill()
    {
        var sut = CreateService();
        // 4 m/s (250 s/km) up a steady 6% grade (0.24 m per second)
        var streams = BuildConstantRunStream(
            samples: 200,
            speedMps: 4.0,
            altitudeAt: i => 100.0 + i * 4.0 * 0.06);

        var gap = sut.ComputeGradeAdjustedPace(streams);

        Assert.NotNull(gap);
        Assert.True(gap!.Value < 220.0, $"Expected uphill GAP well below 250 s/km, got {gap}");
    }

    [Fact]
    public void ComputeAerobicDecoupling_DetectsCardiacDrift()
    {
        var sut = CreateService();
        var n = 200;
        var timestamps = Enumerable.Range(0, n).ToList();
        var nulls = Enumerable.Repeat((double?)null, n).ToList();
        var speed = Enumerable.Repeat((double?)3.5, n).ToList();
        // First half 140 bpm, second half 154 bpm at identical speed => ~10% HR rise => ~9.09% decoupling
        var hr = Enumerable.Range(0, n).Select(i => (int?)(i < n / 2 ? 140 : 154)).ToList();

        var streams = new ActivityStreamData(n, timestamps, nulls, nulls, nulls, nulls, speed, hr, Enumerable.Repeat((int?)null, n).ToList(), Enumerable.Repeat((int?)null, n).ToList());
        var decoupling = sut.ComputeAerobicDecoupling(streams);

        Assert.NotNull(decoupling);
        Assert.InRange(decoupling!.Value, 8.9, 9.2);
    }

    [Fact]
    public void ComputeBestEfforts_FindsFastest1KWindow()
    {
        var sut = CreateService();
        // 0..100s at 3 m/s (300m), 100..300s at 5 m/s (1000m in 200s), 300..400s at 3 m/s (300m)
        var n = 401;
        var timestamps = Enumerable.Range(0, n).ToList();
        var distance = new List<double?>(n);
        double d = 0;
        for (var i = 0; i < n; i++)
        {
            distance.Add(d);
            d += (i >= 100 && i < 300) ? 5.0 : 3.0;
        }

        var nulls = Enumerable.Repeat((double?)null, n).ToList();
        var intNulls = Enumerable.Repeat((int?)null, n).ToList();
        var streams = new ActivityStreamData(n, timestamps, nulls, nulls, nulls, distance, nulls, intNulls, intNulls, intNulls);

        var efforts = sut.ComputeBestEfforts(streams, DateTimeOffset.UnixEpoch);
        var best1K = efforts.Single(e => e.EffortName == "1K");

        Assert.Equal(200, best1K.ElapsedSeconds);
    }

    [Fact]
    public void ComputeTrainingLoadSeries_ComputesBanisterCtlAtlTsb()
    {
        var sut = CreateService();
        var day1 = new DateOnly(2026, 1, 1);
        var day2 = new DateOnly(2026, 1, 2);
        var series = sut.ComputeTrainingLoadSeries(
            new Dictionary<DateOnly, double> { [day1] = 100.0 },
            day1,
            day2);

        Assert.Equal(2, series.Count);
        Assert.Equal(Math.Round(100.0 / 42.0, 2), series[0].Ctl);
        Assert.Equal(Math.Round(100.0 / 7.0, 2), series[0].Atl);
        Assert.True(series[0].Tsb < 0); // acute spike produces negative form
        Assert.True(series[1].Atl < series[0].Atl); // rest day decays ATL
    }

    [Fact]
    public void EstimateRaceTime_ScalesWithRiegelAndReturnsRange()
    {
        var sut = CreateService();
        // 16:00 (960s) 5K -> ~33:21 (2001.4s) 10K with Riegel 1.06
        var prediction = sut.EstimateRaceTime(5000, 960, 10000, "5K");

        Assert.NotNull(prediction);
        Assert.InRange(prediction!.EstimatedSeconds, 1995, 2010);
        Assert.True(prediction.FastSeconds < prediction.EstimatedSeconds);
        Assert.True(prediction.SlowSeconds > prediction.EstimatedSeconds);
        Assert.InRange(prediction.TargetPaceSecPerKm, 199.5, 201.0);
    }

    [Fact]
    public void EvaluateRaceGoal_PrefersLongerEffortsAndComputesGap()
    {
        var sut = CreateService();
        var goal = new RaceGoalSummary(
            Guid.NewGuid(),
            "10K Pamplona",
            new DateOnly(2027, 2, 10),
            10000,
            TargetTimeSeconds: 1980, // 33:00
            IsPrimary: true,
            Status: "active",
            CompletedActivityId: null,
            Notes: null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);

        var recentEfforts = new List<ActivityBestEffort>
        {
            // Very fast 1K interval that would unrealistically predict sub-31 10K
            new("1K", 1000, 170, 185, DateTimeOffset.UtcNow),
            // Realistic 5K effort: 16:00 -> ~33:21 10K
            new("5K", 5000, 960, 178, DateTimeOffset.UtcNow)
        };

        var progress = sut.EvaluateRaceGoal(goal, recentEfforts, new DateOnly(2027, 1, 1));

        Assert.Equal(40, progress.DaysRemaining);
        Assert.Equal(198.0, progress.TargetPaceSecPerKm);
        Assert.NotNull(progress.CurrentEstimate);
        Assert.Equal("5K", progress.CurrentEstimate!.SourceEffortName);
        Assert.NotNull(progress.GapSeconds);
        Assert.True(progress.GapSeconds!.Value > 0); // currently ~21s slower than 33:00 target
    }

    [Fact]
    public void EvaluateRaceGoal_ComputesLinkedActivityTimeAndPaceGaps()
    {
        var sut = CreateService();
        var activityId = Guid.NewGuid();
        var goal = new RaceGoalSummary(
            Guid.NewGuid(),
            "10K Pamplona",
            new DateOnly(2026, 12, 20),
            10000,
            TargetTimeSeconds: 2000, // 33:20 -> 200.0 s/km
            IsPrimary: true,
            Status: "completed",
            CompletedActivityId: activityId,
            Notes: null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);

        var linked = new LinkedActivitySummary(
            activityId,
            "10K Pamplona Oficial",
            new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero),
            10150, // GPS measured 150m extra
            ElapsedSeconds: 1985,
            MovingSeconds: 1980, // 20s faster than 2000s target => 198.0 s/km over official 10K
            AvgPaceSecPerKm: 195.1,
            AvgHr: 178);

        var progress = sut.EvaluateRaceGoal(goal, [], new DateOnly(2027, 1, 1), linked);

        Assert.Equal(linked, progress.LinkedActivity);
        Assert.Equal(-20.0, progress.LinkedTimeGapSeconds);
        // Pace diff is computed against goal distance (198.0 - 200.0 = -2.0 s/km), not GPS distance.
        Assert.Equal(-2.0, progress.LinkedPaceGapSecPerKm);
    }

    [Fact]
    public void ComputePrimaryHrZone_ReturnsMostFrequentedZoneWithTimeAndPct()
    {
        var sut = CreateService();
        // 101 samples (100 intervals of 1s): 30s in Z2 (135 bpm), 70s in Z3 (152 bpm)
        var n = 101;
        var timestamps = Enumerable.Range(0, n).ToList();
        var hr = Enumerable.Range(0, n).Select(i => (int?)(i <= 30 ? 135 : 152)).ToList();
        var nulls = Enumerable.Repeat((double?)null, n).ToList();
        var intNulls = Enumerable.Repeat((int?)null, n).ToList();

        var streams = new ActivityStreamData(n, timestamps, nulls, nulls, nulls, nulls, nulls, hr, intNulls, intNulls);
        var profile = new AthleteHeartRateProfile(48, 192, 172, 100, 125, 145, 165, 180, "LTHR");

        var primary = sut.ComputePrimaryHrZone(streams, profile);

        Assert.NotNull(primary);
        Assert.Equal((short)3, primary!.Zone);
        Assert.Equal(70, primary.Seconds);
        Assert.Equal(70.0, primary.Pct);
    }

    [Fact]
    public void ComputePrimaryHrZone_ReturnsNull_WhenNoHeartRateSamples()
    {
        var sut = CreateService();
        var n = 20;
        var timestamps = Enumerable.Range(0, n).ToList();
        var nulls = Enumerable.Repeat((double?)null, n).ToList();
        var intNulls = Enumerable.Repeat((int?)null, n).ToList();

        var streams = new ActivityStreamData(n, timestamps, nulls, nulls, nulls, nulls, nulls, intNulls, intNulls, intNulls);

        Assert.Null(sut.ComputePrimaryHrZone(streams));
    }

    private static ActivityStreamData BuildConstantRunStream(int samples, double speedMps, Func<int, double> altitudeAt)
    {
        var timestamps = new List<int>(samples);
        var distance = new List<double?>(samples);
        var altitude = new List<double?>(samples);
        var speed = new List<double?>(samples);
        var nulls = new List<double?>(samples);
        var intNulls = new List<int?>(samples);

        for (var i = 0; i < samples; i++)
        {
            timestamps.Add(i);
            distance.Add(i * speedMps);
            altitude.Add(altitudeAt(i));
            speed.Add(speedMps);
            nulls.Add(null);
            intNulls.Add(null);
        }

        return new ActivityStreamData(samples, timestamps, nulls, nulls, altitude, distance, speed, intNulls, intNulls, intNulls);
    }
}
