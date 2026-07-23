using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace DSPVegetationScale
{
    internal static class ExistingVegetationMigration
    {
        private const string RegistrySection = "0 - General / 常规";
        private const string RegistryKey = "Migrated planet factories / 已迁移星球工厂";
        private const string GiantRegistryPrefix = "G:";
        private const string GiantFifteenRegistryPrefix = "G15:";
        private static readonly object RegistryLock = new object();
        private static readonly HashSet<string> MigratedPlanets = new HashSet<string>(StringComparer.Ordinal);

        private static DistributionSettings settings;
        private static ConfigEntry<string> registry;

        internal static void Apply(
            Harmony harmony,
            DistributionSettings distributionSettings,
            ConfigFile config)
        {
            settings = distributionSettings ?? throw new ArgumentNullException(nameof(distributionSettings));
            registry = config.Bind(
                RegistrySection,
                RegistryKey,
                string.Empty,
                "Tracks one-time existing-save vegetation migration. Do not edit. / 记录旧存档植被的一次性迁移，请勿修改。");
            LoadRegistry(registry.Value);

            MethodInfo initialize = AccessTools.Method(
                typeof(PlanetFactory),
                nameof(PlanetFactory.Init),
                new[] { typeof(GameData), typeof(PlanetData), typeof(int) });
            MethodInfo import = AccessTools.Method(
                typeof(PlanetFactory),
                nameof(PlanetFactory.Import),
                new[] { typeof(int), typeof(GameData), typeof(Stream), typeof(BinaryReader) });
            if (initialize == null || import == null)
            {
                throw new MissingMethodException("PlanetFactory.Init/Import signature has changed.");
            }

            HarmonyMethod postfix = new HarmonyMethod(
                typeof(ExistingVegetationMigration),
                nameof(MigrateFactoryPostfix));
            harmony.Patch(initialize, postfix: postfix);
            harmony.Patch(import, postfix: postfix);
        }

        private static void MigrateFactoryPostfix(PlanetFactory __instance)
        {
            PlanetData planet = __instance?.planet;
            if (planet == null
                || __instance.vegePool == null
                || __instance.vegeCursor <= 1
                || settings == null)
            {
                return;
            }

            string key = CreatePlanetKey(planet);
            string giantKey = GiantRegistryPrefix + key;
            string giantFifteenKey = GiantFifteenRegistryPrefix + key;
            bool normalMigrationComplete = IsMigrated(key);
            bool giantMigrationComplete = IsMigrated(giantKey);
            bool giantFifteenMigrationComplete = IsMigrated(giantFifteenKey);
            bool generatedThisSession = GiantVegetationApplicator.WasProcessed(planet);
            if (normalMigrationComplete
                && giantMigrationComplete
                && giantFifteenMigrationComplete)
            {
                return;
            }

            if (!normalMigrationComplete)
            {
                if (!generatedThisSession && !AppearsAlreadyScaled(__instance))
                {
                    PlanetVegetationProfile profile = VegetationDistribution.CreateProfile(
                        planet.seed,
                        planet.id,
                        settings);
                    for (int vegetationId = 1; vegetationId < __instance.vegeCursor; vegetationId++)
                    {
                        ref VegeData vegetation = ref __instance.vegePool[vegetationId];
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
                        vegetation.scl *= VegetationDistribution.SampleMultiplier(profile, plantKey);
                    }
                }

                MarkMigrated(key);
            }

            if (!giantMigrationComplete)
            {
                GiantVegetationApplicator.Apply(
                    planet,
                    __instance.vegePool,
                    __instance.vegeCursor,
                    settings);
                MarkMigrated(giantKey);
                MarkMigrated(giantFifteenKey);
            }
            else if (!giantFifteenMigrationComplete)
            {
                if (ModConfig.UpgradeLegacyGiantVegetation && !generatedThisSession)
                {
                    GiantVegetationApplicator.UpgradeLegacyMultipliers(
                        planet,
                        __instance.vegePool,
                        __instance.vegeCursor,
                        settings);
                }

                MarkMigrated(giantFifteenKey);
            }
        }

        private static bool AppearsAlreadyScaled(PlanetFactory factory)
        {
            int inspected = 0;
            int scaledEvidence = 0;
            int stride = Math.Max(1, (factory.vegeCursor - 1) / 512);
            for (int vegetationId = 1; vegetationId < factory.vegeCursor; vegetationId += stride)
            {
                VegeData vegetation = factory.vegePool[vegetationId];
                if (vegetation.id != vegetationId)
                {
                    continue;
                }

                VegeProto prototype = LDB.veges.Select(vegetation.protoId);
                if (prototype == null)
                {
                    continue;
                }

                Vector4 range = prototype.ScaleRange;
                float maximumVertical = Math.Max(0.1f, 1f + range.y);
                float maximumHorizontal = maximumVertical * Math.Max(0.1f, 1f + range.w);
                inspected++;
                if (Mathf.Abs(vegetation.scl.y) > maximumVertical * 1.15f
                    || Mathf.Abs(vegetation.scl.x) > maximumHorizontal * 1.15f
                    || Mathf.Abs(vegetation.scl.z) > maximumHorizontal * 1.15f)
                {
                    scaledEvidence++;
                }
            }

            return inspected > 0
                && (scaledEvidence >= 8 || scaledEvidence * 4 >= inspected);
        }

        private static string CreatePlanetKey(PlanetData planet)
        {
            return planet.id.ToString(CultureInfo.InvariantCulture)
                + ":"
                + ((uint)planet.seed).ToString("X8", CultureInfo.InvariantCulture);
        }

        private static void LoadRegistry(string serialized)
        {
            lock (RegistryLock)
            {
                MigratedPlanets.Clear();
                if (string.IsNullOrWhiteSpace(serialized))
                {
                    return;
                }

                string[] keys = serialized.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < keys.Length; i++)
                {
                    MigratedPlanets.Add(keys[i]);
                }
            }
        }

        private static void MarkMigrated(string key)
        {
            lock (RegistryLock)
            {
                if (!MigratedPlanets.Add(key))
                {
                    return;
                }

                registry.Value = string.Join(";", MigratedPlanets);
            }
        }

        private static bool IsMigrated(string key)
        {
            lock (RegistryLock)
            {
                return MigratedPlanets.Contains(key);
            }
        }
    }
}
