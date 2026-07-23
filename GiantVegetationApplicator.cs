using System;
using System.Collections.Generic;

namespace DSPVegetationScale
{
    internal static class GiantVegetationApplicator
    {
        private static readonly object ProcessedPlanetsLock = new object();
        private static readonly HashSet<PlanetData> ProcessedPlanets = new HashSet<PlanetData>();

        internal static int Apply(
            PlanetData planet,
            VegeData[] vegetationPool,
            int vegetationCursor,
            DistributionSettings settings)
        {
            if (planet == null || settings == null)
            {
                return 0;
            }

            lock (ProcessedPlanetsLock)
            {
                if (ProcessedPlanets.Contains(planet))
                {
                    return 0;
                }

                int appliedCount = ApplyCore(
                    planet,
                    vegetationPool,
                    vegetationCursor,
                    settings,
                    replaceNormalDistributionMultiplier: true);
                ProcessedPlanets.Add(planet);
                return appliedCount;
            }
        }

        internal static int UpgradeLegacyMultipliers(
            PlanetData planet,
            VegeData[] vegetationPool,
            int vegetationCursor,
            DistributionSettings settings)
        {
            if (planet == null || settings == null)
            {
                return 0;
            }

            lock (ProcessedPlanetsLock)
            {
                if (ProcessedPlanets.Contains(planet))
                {
                    return 0;
                }

                int appliedCount = ApplyCore(
                    planet,
                    vegetationPool,
                    vegetationCursor,
                    settings,
                    replaceNormalDistributionMultiplier: false);
                ProcessedPlanets.Add(planet);
                return appliedCount;
            }
        }

        internal static bool WasProcessed(PlanetData planet)
        {
            if (planet == null)
            {
                return false;
            }

            lock (ProcessedPlanetsLock)
            {
                return ProcessedPlanets.Contains(planet);
            }
        }

        private static int ApplyCore(
            PlanetData planet,
            VegeData[] vegetationPool,
            int vegetationCursor,
            DistributionSettings settings,
            bool replaceNormalDistributionMultiplier)
        {
            if (vegetationPool == null
                || vegetationPool.Length <= 1
                || vegetationCursor <= 1
                || settings.GiantMaximumCount <= 0
                || !VegetationDistribution.ShouldGenerateGiantVegetation(
                    planet.seed,
                    planet.id,
                    settings))
            {
                return 0;
            }

            int targetCount = VegetationDistribution.GetGiantVegetationCount(
                planet.seed,
                planet.id,
                settings);
            if (targetCount <= 0)
            {
                return 0;
            }

            targetCount = Math.Min(targetCount, vegetationPool.Length - 1);
            int[] selectedIds = new int[targetCount];
            uint[] selectedKeys = new uint[targetCount];
            uint[] selectedScores = new uint[targetCount];
            int selectedCount = 0;
            int limit = Math.Min(vegetationCursor, vegetationPool.Length);

            for (int vegetationId = 1; vegetationId < limit; vegetationId++)
            {
                VegeData vegetation = vegetationPool[vegetationId];
                if (vegetation.id != vegetationId)
                {
                    continue;
                }

                uint plantKey = VegetationDistribution.CreatePlantKey(
                    planet.seed,
                    planet.id,
                    vegetationId,
                    vegetation.protoId,
                    vegetation.pos.x,
                    vegetation.pos.y,
                    vegetation.pos.z);
                uint score = VegetationDistribution.GetGiantSelectionScore(plantKey);

                if (selectedCount < targetCount)
                {
                    selectedIds[selectedCount] = vegetationId;
                    selectedKeys[selectedCount] = plantKey;
                    selectedScores[selectedCount] = score;
                    selectedCount++;
                    continue;
                }

                int worstIndex = FindWorstCandidate(selectedIds, selectedScores, selectedCount);
                if (IsBetterCandidate(score, vegetationId, selectedScores[worstIndex], selectedIds[worstIndex]))
                {
                    selectedIds[worstIndex] = vegetationId;
                    selectedKeys[worstIndex] = plantKey;
                    selectedScores[worstIndex] = score;
                }
            }

            PlanetVegetationProfile profile = replaceNormalDistributionMultiplier
                ? VegetationDistribution.CreateProfile(planet.seed, planet.id, settings)
                : default(PlanetVegetationProfile);
            for (int index = 0; index < selectedCount; index++)
            {
                ref VegeData vegetation = ref vegetationPool[selectedIds[index]];
                float previousMultiplier = replaceNormalDistributionMultiplier
                    ? VegetationDistribution.SampleMultiplier(profile, selectedKeys[index])
                    : VegetationDistribution.SampleGiantMultiplier(
                        selectedKeys[index],
                        DistributionSettings.LegacyGiantMinimumMultiplier,
                        DistributionSettings.LegacyGiantMaximumMultiplier);
                float giantMultiplier = VegetationDistribution.SampleGiantMultiplier(
                    selectedKeys[index],
                    settings);
                float replacementRatio = giantMultiplier / previousMultiplier;
                vegetation.scl.x *= replacementRatio;
                vegetation.scl.y *= replacementRatio;
                vegetation.scl.z *= replacementRatio;
            }

            return selectedCount;
        }

        private static int FindWorstCandidate(int[] ids, uint[] scores, int count)
        {
            int worstIndex = 0;
            for (int index = 1; index < count; index++)
            {
                if (scores[index] > scores[worstIndex]
                    || (scores[index] == scores[worstIndex] && ids[index] > ids[worstIndex]))
                {
                    worstIndex = index;
                }
            }

            return worstIndex;
        }

        private static bool IsBetterCandidate(
            uint score,
            int vegetationId,
            uint existingScore,
            int existingVegetationId)
        {
            return score < existingScore
                || (score == existingScore && vegetationId < existingVegetationId);
        }

    }
}
