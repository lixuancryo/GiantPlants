using System;

namespace DSPVegetationScale
{
    internal enum VegetationSizeMode
    {
        SuperLarge = 0,
        Large = 1,
        TriplePeak = 2
    }

    internal sealed class DistributionSettings
    {
        internal const float HardMaximumMultiplier = 7f;
        internal const float GiantHardMaximumMultiplier = 15f;
        internal const float LegacyGiantMinimumMultiplier = 5f;
        internal const float LegacyGiantMaximumMultiplier = 7f;
        internal const float MinimumPeakSeparation = 1.25f;

        internal DistributionSettings(
            float superLargeMinimum,
            float superLargeMaximum,
            float largeMinimum,
            float largeMaximum,
            float tripleSmallMinimum,
            float tripleSmallMaximum,
            float tripleMediumMinimum,
            float tripleMediumMaximum,
            float tripleLargeMinimum,
            float tripleLargeMaximum,
            float giantPlanetChance = 0.5f,
            int giantMinimumCount = 5,
            int giantMaximumCount = 15,
            float giantMinimumMultiplier = 8f,
            float giantMaximumMultiplier = 15f)
        {
            NormalizeRange(superLargeMinimum, superLargeMaximum, out float normalizedMinimum, out float normalizedMaximum);
            SuperLargeMinimum = normalizedMinimum;
            SuperLargeMaximum = normalizedMaximum;

            NormalizeRange(largeMinimum, largeMaximum, out normalizedMinimum, out normalizedMaximum);
            LargeMinimum = normalizedMinimum;
            LargeMaximum = normalizedMaximum;

            NormalizeRange(tripleSmallMinimum, tripleSmallMaximum, out normalizedMinimum, out normalizedMaximum);
            TripleSmallMinimum = normalizedMinimum;
            TripleSmallMaximum = normalizedMaximum;

            NormalizeRange(tripleMediumMinimum, tripleMediumMaximum, out normalizedMinimum, out normalizedMaximum);
            TripleMediumMinimum = normalizedMinimum;
            TripleMediumMaximum = normalizedMaximum;

            NormalizeRange(tripleLargeMinimum, tripleLargeMaximum, out normalizedMinimum, out normalizedMaximum);
            TripleLargeMinimum = normalizedMinimum;
            TripleLargeMaximum = normalizedMaximum;

            GiantPlanetChance = Clamp(giantPlanetChance, 0f, 1f);
            giantMinimumCount = Math.Max(0, Math.Min(100, giantMinimumCount));
            giantMaximumCount = Math.Max(0, Math.Min(100, giantMaximumCount));
            GiantMinimumCount = Math.Min(giantMinimumCount, giantMaximumCount);
            GiantMaximumCount = Math.Max(giantMinimumCount, giantMaximumCount);
            NormalizeGiantRange(
                giantMinimumMultiplier,
                giantMaximumMultiplier,
                out normalizedMinimum,
                out normalizedMaximum);
            GiantMinimumMultiplier = normalizedMinimum;
            GiantMaximumMultiplier = normalizedMaximum;
        }

        internal float SuperLargeMinimum { get; }

        internal float SuperLargeMaximum { get; }

        internal float LargeMinimum { get; }

        internal float LargeMaximum { get; }

        internal float TripleSmallMinimum { get; }

        internal float TripleSmallMaximum { get; }

        internal float TripleMediumMinimum { get; }

        internal float TripleMediumMaximum { get; }

        internal float TripleLargeMinimum { get; }

        internal float TripleLargeMaximum { get; }

        internal float GiantPlanetChance { get; }

        internal int GiantMinimumCount { get; }

        internal int GiantMaximumCount { get; }

        internal float GiantMinimumMultiplier { get; }

        internal float GiantMaximumMultiplier { get; }

        internal static DistributionSettings CreateDefaults()
        {
            return new DistributionSettings(
                3.5f,
                5f,
                2.5f,
                3.5f,
                1f,
                1.5f,
                2.5f,
                3.5f,
                4.75f,
                6f,
                0.5f,
                5,
                15,
                8f,
                15f);
        }

        private static void NormalizeRange(float first, float second, out float minimum, out float maximum)
        {
            first = Clamp(first, 1f, HardMaximumMultiplier);
            second = Clamp(second, 1f, HardMaximumMultiplier);
            minimum = Math.Min(first, second);
            maximum = Math.Max(first, second);
        }

        private static void NormalizeGiantRange(float first, float second, out float minimum, out float maximum)
        {
            first = Clamp(first, 1f, GiantHardMaximumMultiplier);
            second = Clamp(second, 1f, GiantHardMaximumMultiplier);
            minimum = Math.Min(first, second);
            maximum = Math.Max(first, second);
        }

        internal static float Clamp(float value, float minimum, float maximum)
        {
            return Math.Min(maximum, Math.Max(minimum, value));
        }
    }

    internal struct PlanetVegetationProfile
    {
        internal PlanetVegetationProfile(VegetationSizeMode mode, float firstPeak, float secondPeak, float thirdPeak)
        {
            Mode = mode;
            FirstPeak = firstPeak;
            SecondPeak = secondPeak;
            ThirdPeak = thirdPeak;
        }

        internal VegetationSizeMode Mode { get; }

        internal float FirstPeak { get; }

        internal float SecondPeak { get; }

        internal float ThirdPeak { get; }
    }

    internal static class VegetationDistribution
    {
        private const int BinomialTrials = 12;
        private const int BinomialMidpoint = BinomialTrials / 2;
        private const float BelowPeakShare = 0.75f;

        internal static PlanetVegetationProfile CreateProfile(
            int planetSeed,
            int planetId,
            DistributionSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            uint seed = Combine((uint)planetSeed, (uint)planetId, 0x6d2b79f5u);
            VegetationSizeMode mode = (VegetationSizeMode)(Mix(seed) % 3u);

            if (mode == VegetationSizeMode.SuperLarge)
            {
                float peak = PickPeak(settings.SuperLargeMinimum, settings.SuperLargeMaximum, Mix(seed ^ 0xa341316cu));
                return new PlanetVegetationProfile(mode, peak, 0, 0);
            }

            if (mode == VegetationSizeMode.Large)
            {
                float peak = PickPeak(settings.LargeMinimum, settings.LargeMaximum, Mix(seed ^ 0xc8013ea4u));
                return new PlanetVegetationProfile(mode, peak, 0, 0);
            }

            float[] peaks =
            {
                PickPeak(settings.TripleSmallMinimum, settings.TripleSmallMaximum, Mix(seed ^ 0xad90777du)),
                PickPeak(settings.TripleMediumMinimum, settings.TripleMediumMaximum, Mix(seed ^ 0x7e95761eu)),
                PickPeak(settings.TripleLargeMinimum, settings.TripleLargeMaximum, Mix(seed ^ 0x4cf5ad43u))
            };
            Array.Sort(peaks);
            SeparateTriplePeaks(peaks);
            return new PlanetVegetationProfile(mode, peaks[0], peaks[1], peaks[2]);
        }

        internal static uint CreatePlantKey(
            int planetSeed,
            int planetId,
            int vegetationIndex,
            int prototypeId,
            float x,
            float y,
            float z)
        {
            uint key = Combine((uint)planetSeed, (uint)planetId, (uint)vegetationIndex);
            key = Combine(key, (uint)prototypeId, (uint)QuantizePosition(x));
            key = Combine(key, (uint)QuantizePosition(y), (uint)QuantizePosition(z));
            return Mix(key);
        }

        internal static float SampleMultiplier(PlanetVegetationProfile profile, uint plantKey)
        {
            float multiplier;
            if (profile.Mode == VegetationSizeMode.TriplePeak)
            {
                multiplier = SampleTriplePeak(profile, plantKey);
            }
            else
            {
                multiplier = SampleSinglePeak(profile.FirstPeak, plantKey);
            }

            return Clamp(multiplier, 1f, DistributionSettings.HardMaximumMultiplier);
        }

        internal static bool ShouldGenerateGiantVegetation(
            int planetSeed,
            int planetId,
            DistributionSettings settings)
        {
            uint seed = Combine((uint)planetSeed, (uint)planetId, 0xb5297a4du);
            return ToUnit(Mix(seed ^ 0x68e31da4u)) < settings.GiantPlanetChance;
        }

        internal static int GetGiantVegetationCount(
            int planetSeed,
            int planetId,
            DistributionSettings settings)
        {
            uint seed = Combine((uint)planetSeed, (uint)planetId, 0x1b56c4e9u);
            int range = settings.GiantMaximumCount - settings.GiantMinimumCount + 1;
            return settings.GiantMinimumCount + (int)(Mix(seed ^ 0x9e3779b9u) % (uint)range);
        }

        internal static uint GetGiantSelectionScore(uint plantKey)
        {
            return Mix(plantKey ^ 0x7f4a7c15u);
        }

        internal static float SampleGiantMultiplier(
            uint plantKey,
            DistributionSettings settings)
        {
            return SampleGiantMultiplier(
                plantKey,
                settings.GiantMinimumMultiplier,
                settings.GiantMaximumMultiplier);
        }

        internal static float SampleGiantMultiplier(
            uint plantKey,
            float minimumMultiplier,
            float maximumMultiplier)
        {
            minimumMultiplier = DistributionSettings.Clamp(
                minimumMultiplier,
                1f,
                DistributionSettings.GiantHardMaximumMultiplier);
            maximumMultiplier = DistributionSettings.Clamp(
                maximumMultiplier,
                1f,
                DistributionSettings.GiantHardMaximumMultiplier);
            return PickPeak(
                Math.Min(minimumMultiplier, maximumMultiplier),
                Math.Max(minimumMultiplier, maximumMultiplier),
                Mix(plantKey ^ 0x94d049bbu));
        }

        private static float SampleSinglePeak(float peak, uint key)
        {
            bool belowPeak = ToUnit(Mix(key ^ 0x9e3779b9u)) < BelowPeakShare;
            float distance = SampleBinomialDistance(key ^ 0x85ebca6bu);
            float halfWidth = Math.Max(0.75f, peak * 0.45f);
            float available = belowPeak
                ? Math.Max(0f, peak - 1f)
                : Math.Max(0f, DistributionSettings.HardMaximumMultiplier - peak);
            float extent = Math.Min(halfWidth, available);
            return belowPeak ? peak - distance * extent : peak + distance * extent;
        }

        private static float SampleTriplePeak(PlanetVegetationProfile profile, uint key)
        {
            float groupRoll = ToUnit(Mix(key ^ 0x27d4eb2fu));
            float peak;
            float leftGap;
            float rightGap;
            if (groupRoll < 1f / 3f)
            {
                peak = profile.FirstPeak;
                leftGap = peak - 1f;
                rightGap = profile.SecondPeak - peak;
            }
            else if (groupRoll < 2f / 3f)
            {
                peak = profile.SecondPeak;
                leftGap = peak - profile.FirstPeak;
                rightGap = profile.ThirdPeak - peak;
            }
            else
            {
                peak = profile.ThirdPeak;
                leftGap = peak - profile.SecondPeak;
                rightGap = DistributionSettings.HardMaximumMultiplier - peak;
            }

            bool belowPeak = ToUnit(Mix(key ^ 0x165667b1u)) < 0.5f;
            float selectedGap = belowPeak ? leftGap : rightGap;
            if (selectedGap <= 0f)
            {
                belowPeak = !belowPeak;
                selectedGap = belowPeak ? leftGap : rightGap;
            }

            // Staying below 40% of the adjacent peak gap keeps the three kernels visibly separate.
            float extent = Math.Min(2.75f, Math.Max(0f, selectedGap * 0.38f));
            float distance = SampleBinomialDistance(key ^ 0xd3a2646cu);
            return belowPeak ? peak - distance * extent : peak + distance * extent;
        }

        private static float SampleBinomialDistance(uint key)
        {
            int successes = 0;
            uint state = key;
            for (int trial = 0; trial < BinomialTrials; trial++)
            {
                state = Mix(state + 0x9e3779b9u + (uint)trial);
                if ((state & 1u) != 0u)
                {
                    successes++;
                }
            }

            int distanceFromMode = Math.Max(0, Math.Abs(successes - BinomialMidpoint) - 1);
            float jitter = ToUnit(Mix(state ^ 0x94d049bbu));
            const float jitterWidth = 0.25f;
            return (distanceFromMode + jitter * jitterWidth) /
                (BinomialMidpoint - 1f + jitterWidth);
        }

        private static void SeparateTriplePeaks(float[] peaks)
        {
            float separation = DistributionSettings.MinimumPeakSeparation;
            float maximum = DistributionSettings.HardMaximumMultiplier;

            peaks[0] = DistributionSettings.Clamp(peaks[0], 1f, maximum - separation * 2f);
            peaks[1] = DistributionSettings.Clamp(peaks[1], peaks[0] + separation, maximum - separation);
            peaks[2] = DistributionSettings.Clamp(peaks[2], peaks[1] + separation, maximum);
        }

        private static float PickPeak(float minimum, float maximum, uint random)
        {
            if (maximum <= minimum)
            {
                return minimum;
            }

            float value = minimum + (maximum - minimum) * ToUnit(random);
            return (float)Math.Round(value * 10f, MidpointRounding.AwayFromZero) / 10f;
        }

        private static int QuantizePosition(float value)
        {
            return (int)Math.Round(value * 1000f, MidpointRounding.AwayFromZero);
        }

        private static uint Combine(uint first, uint second, uint third)
        {
            uint hash = 0x811c9dc5u;
            hash = Mix(hash ^ first);
            hash = Mix(hash ^ second);
            return Mix(hash ^ third);
        }

        private static uint Mix(uint value)
        {
            value ^= value >> 16;
            value *= 0x7feb352du;
            value ^= value >> 15;
            value *= 0x846ca68bu;
            value ^= value >> 16;
            return value;
        }

        private static float ToUnit(uint value)
        {
            return (value & 0x00ffffffu) / 16777216f;
        }

        private static float Clamp(float value, float minimum, float maximum)
        {
            return Math.Min(maximum, Math.Max(minimum, value));
        }
    }
}
