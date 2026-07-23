using System;
using DSPVegetationScale;

internal static class Program
{
    private static int Main()
    {
        try
        {
            VerifyDeterminism();
            VerifyPlanetModesAreBalanced();
            VerifyDefaultPeakRanges();
            VerifySinglePeakAsymmetry();
            VerifyTriplePeaks();
            VerifyGiantVegetationDistribution();
            VerifyHardLimitsAndRangeNormalization();
            Console.WriteLine("All DSPVegetationScale distribution tests passed.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }

    private static void VerifyDeterminism()
    {
        DistributionSettings settings = DistributionSettings.CreateDefaults();
        PlanetVegetationProfile first = VegetationDistribution.CreateProfile(123456, 104, settings);
        PlanetVegetationProfile second = VegetationDistribution.CreateProfile(123456, 104, settings);
        AssertEqual(first.Mode, second.Mode, "profile mode determinism");
        AssertNear(first.FirstPeak, second.FirstPeak, 0f, "first peak determinism");
        AssertNear(first.SecondPeak, second.SecondPeak, 0f, "second peak determinism");
        AssertNear(first.ThirdPeak, second.ThirdPeak, 0f, "third peak determinism");

        uint firstKey = VegetationDistribution.CreatePlantKey(123456, 104, 77, 23, 1.25f, -2f, 199.75f);
        uint secondKey = VegetationDistribution.CreatePlantKey(123456, 104, 77, 23, 1.25f, -2f, 199.75f);
        AssertEqual(firstKey, secondKey, "plant key determinism");
        AssertNear(
            VegetationDistribution.SampleMultiplier(first, firstKey),
            VegetationDistribution.SampleMultiplier(second, secondKey),
            0f,
            "multiplier determinism");
    }

    private static void VerifyPlanetModesAreBalanced()
    {
        DistributionSettings settings = DistributionSettings.CreateDefaults();
        int[] counts = new int[3];
        const int samples = 60000;
        for (int seed = 1; seed <= samples; seed++)
        {
            PlanetVegetationProfile profile = VegetationDistribution.CreateProfile(seed * 7919, seed, settings);
            counts[(int)profile.Mode]++;
        }

        for (int mode = 0; mode < counts.Length; mode++)
        {
            double share = counts[mode] / (double)samples;
            AssertNear(1d / 3d, share, 0.01, $"mode {mode} share");
        }
    }

    private static void VerifyDefaultPeakRanges()
    {
        DistributionSettings settings = DistributionSettings.CreateDefaults();
        for (int seed = 1; seed <= 20000; seed++)
        {
            PlanetVegetationProfile profile = VegetationDistribution.CreateProfile(seed * 3571, seed + 100, settings);
            if (profile.Mode == VegetationSizeMode.SuperLarge)
            {
                AssertBetween(profile.FirstPeak, 3.5f, 5f, "super-large peak");
            }
            else if (profile.Mode == VegetationSizeMode.Large)
            {
                AssertBetween(profile.FirstPeak, 2.5f, 3.5f, "large peak");
            }

            AssertNear(
                profile.FirstPeak,
                Math.Round(profile.FirstPeak * 10f) / 10f,
                0.0001f,
                "peak precision");
        }
    }

    private static void VerifySinglePeakAsymmetry()
    {
        VerifySinglePeakAsymmetry(new PlanetVegetationProfile(VegetationSizeMode.SuperLarge, 4.5f, 0f, 0f));
        VerifySinglePeakAsymmetry(new PlanetVegetationProfile(VegetationSizeMode.Large, 3f, 0f, 0f));
    }

    private static void VerifySinglePeakAsymmetry(PlanetVegetationProfile profile)
    {
        const int samples = 100000;
        int below = 0;
        int above = 0;
        int[] histogram = new int[71];
        for (uint key = 1; key <= samples; key++)
        {
            float multiplier = VegetationDistribution.SampleMultiplier(profile, key * 2654435761u);
            if (multiplier < profile.FirstPeak)
            {
                below++;
            }
            else if (multiplier > profile.FirstPeak)
            {
                above++;
            }

            int bin = Math.Min(histogram.Length - 1, (int)(multiplier * 10f));
            histogram[bin]++;
        }

        AssertNear(0.75, below / (double)(below + above), 0.01, $"{profile.Mode} below-peak share");
        int peakBin = (int)(profile.FirstPeak * 10f);
        int highestBin = FindHighestBin(histogram);
        Assert(Math.Abs(highestBin - peakBin) <= 2, $"{profile.Mode} histogram should peak near {profile.FirstPeak}x");
    }

    private static void VerifyTriplePeaks()
    {
        DistributionSettings settings = DistributionSettings.CreateDefaults();
        PlanetVegetationProfile profile = FindProfile(VegetationSizeMode.TriplePeak, settings);
        Assert(profile.SecondPeak - profile.FirstPeak >= DistributionSettings.MinimumPeakSeparation, "first triple-peak gap");
        Assert(profile.ThirdPeak - profile.SecondPeak >= DistributionSettings.MinimumPeakSeparation, "second triple-peak gap");

        int[] groups = new int[3];
        const int samples = 120000;
        float firstBoundary = (profile.FirstPeak + profile.SecondPeak) * 0.5f;
        float secondBoundary = (profile.SecondPeak + profile.ThirdPeak) * 0.5f;
        for (uint key = 1; key <= samples; key++)
        {
            float multiplier = VegetationDistribution.SampleMultiplier(profile, key * 2246822519u);
            int group = multiplier < firstBoundary ? 0 : (multiplier < secondBoundary ? 1 : 2);
            groups[group]++;
        }

        for (int group = 0; group < groups.Length; group++)
        {
            AssertNear(1d / 3d, groups[group] / (double)samples, 0.01, $"triple group {group} share");
        }
    }

    private static void VerifyHardLimitsAndRangeNormalization()
    {
        DistributionSettings settings = new DistributionSettings(
            99f,
            -4f,
            40f,
            35f,
            7f,
            7f,
            7f,
            7f,
            7f,
            7f);
        AssertNear(1f, settings.SuperLargeMinimum, 0f, "reversed and clamped minimum");
        AssertNear(7f, settings.SuperLargeMaximum, 0f, "reversed and clamped maximum");

        for (int seed = 1; seed <= 5000; seed++)
        {
            PlanetVegetationProfile profile = VegetationDistribution.CreateProfile(seed, seed * 17, settings);
            if (profile.Mode == VegetationSizeMode.TriplePeak)
            {
                Assert(profile.SecondPeak - profile.FirstPeak >= DistributionSettings.MinimumPeakSeparation, "normalized first gap");
                Assert(profile.ThirdPeak - profile.SecondPeak >= DistributionSettings.MinimumPeakSeparation, "normalized second gap");
            }

            for (uint key = 1; key <= 30; key++)
            {
                float multiplier = VegetationDistribution.SampleMultiplier(profile, key * (uint)(seed + 1));
                Assert(multiplier >= 1f, "multiplier below 1x");
                Assert(multiplier <= DistributionSettings.HardMaximumMultiplier, "multiplier above hard 7x cap");
            }
        }
    }

    private static void VerifyGiantVegetationDistribution()
    {
        DistributionSettings settings = DistributionSettings.CreateDefaults();
        const int planets = 60000;
        int giantPlanets = 0;
        for (int seed = 1; seed <= planets; seed++)
        {
            int planetSeed = seed * 6151;
            int planetId = seed + 200;
            bool firstDecision = VegetationDistribution.ShouldGenerateGiantVegetation(
                planetSeed,
                planetId,
                settings);
            bool secondDecision = VegetationDistribution.ShouldGenerateGiantVegetation(
                planetSeed,
                planetId,
                settings);
            AssertEqual(firstDecision, secondDecision, "giant planet determinism");
            if (!firstDecision)
            {
                continue;
            }

            giantPlanets++;
            int firstCount = VegetationDistribution.GetGiantVegetationCount(
                planetSeed,
                planetId,
                settings);
            int secondCount = VegetationDistribution.GetGiantVegetationCount(
                planetSeed,
                planetId,
                settings);
            AssertEqual(firstCount, secondCount, "giant count determinism");
            Assert(firstCount >= 5 && firstCount <= 15, "giant count outside 5-15");

            uint plantKey = VegetationDistribution.CreatePlantKey(
                planetSeed,
                planetId,
                seed % 1000 + 1,
                seed % 50 + 1,
                seed * 0.01f,
                seed * -0.02f,
                200f);
            float firstMultiplier = VegetationDistribution.SampleGiantMultiplier(plantKey, settings);
            float secondMultiplier = VegetationDistribution.SampleGiantMultiplier(plantKey, settings);
            AssertNear(firstMultiplier, secondMultiplier, 0f, "giant multiplier determinism");
            AssertBetween(firstMultiplier, 8f, 15f, "giant multiplier");
        }

        AssertNear(0.5, giantPlanets / (double)planets, 0.01, "giant planet share");

        DistributionSettings normalized = new DistributionSettings(
            3.5f, 5f,
            2.5f, 3.5f,
            1f, 1.5f,
            2.5f, 3.5f,
            4.75f, 6f,
            2f,
            500,
            -5,
            20f,
            -3f);
        AssertNear(1f, normalized.GiantPlanetChance, 0f, "giant chance clamp");
        AssertEqual(0, normalized.GiantMinimumCount, "giant minimum count normalization");
        AssertEqual(100, normalized.GiantMaximumCount, "giant maximum count normalization");
        AssertNear(1f, normalized.GiantMinimumMultiplier, 0f, "giant minimum multiplier clamp");
        AssertNear(15f, normalized.GiantMaximumMultiplier, 0f, "giant maximum multiplier clamp");
    }

    private static PlanetVegetationProfile FindProfile(
        VegetationSizeMode requestedMode,
        DistributionSettings settings)
    {
        for (int seed = 1; seed < 10000; seed++)
        {
            PlanetVegetationProfile profile = VegetationDistribution.CreateProfile(seed, seed + 1, settings);
            if (profile.Mode == requestedMode)
            {
                return profile;
            }
        }

        throw new InvalidOperationException($"Could not find a {requestedMode} profile.");
    }

    private static int FindHighestBin(int[] bins)
    {
        int highest = 0;
        for (int i = 1; i < bins.Length; i++)
        {
            if (bins[i] > bins[highest])
            {
                highest = i;
            }
        }

        return highest;
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void AssertBetween(float actual, float minimum, float maximum, string message)
    {
        if (actual < minimum || actual > maximum)
        {
            throw new InvalidOperationException($"{message}: {actual} was outside [{minimum}, {maximum}]");
        }
    }

    private static void AssertEqual<T>(T expected, T actual, string message)
    {
        if (!Equals(expected, actual))
        {
            throw new InvalidOperationException($"{message}: expected {expected}, actual {actual}");
        }
    }

    private static void AssertNear(double expected, double actual, double tolerance, string message)
    {
        if (Math.Abs(expected - actual) > tolerance)
        {
            throw new InvalidOperationException(
                $"{message}: expected {expected}, actual {actual}, tolerance {tolerance}");
        }
    }
}
