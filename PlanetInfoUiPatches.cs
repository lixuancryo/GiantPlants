using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace DSPVegetationScale
{
    internal static class PlanetInfoUiPatches
    {
        private const int ScaleEntryMarker = -73001;
        private const int GiantEntryMarker = -73002;
        private static MethodInfo getEntryMethod;
        private static DistributionSettings settings;
        private static readonly Dictionary<UIPlanetDetail, PanelEntries> AddedEntries =
            new Dictionary<UIPlanetDetail, PanelEntries>();

        internal static void Apply(Harmony harmony, DistributionSettings distributionSettings)
        {
            if (harmony == null)
            {
                throw new ArgumentNullException(nameof(harmony));
            }

            settings = distributionSettings ?? throw new ArgumentNullException(nameof(distributionSettings));
            MethodInfo setResCount = AccessTools.Method(
                typeof(UIPlanetDetail),
                nameof(UIPlanetDetail.SetResCount),
                new[] { typeof(int) });
            getEntryMethod = AccessTools.Method(
                typeof(UIPlanetDetail),
                "GetEntry",
                Type.EmptyTypes);
            if (setResCount == null || getEntryMethod == null)
            {
                throw new MissingMethodException(
                    "UIPlanetDetail.SetResCount/GetEntry has changed.");
            }

            harmony.Patch(
                setResCount,
                prefix: new HarmonyMethod(
                    typeof(PlanetInfoUiPatches),
                    nameof(SetResCountPrefix))
                {
                    priority = Priority.First
                });
        }

        private static void SetResCountPrefix(
            UIPlanetDetail __instance,
            ref int count,
            UIResAmountEntry ___tipEntry)
        {
            PlanetData planet = __instance?.planet;
            List<UIResAmountEntry> entries = __instance?.entries;
            if (planet == null || entries == null || settings == null)
            {
                return;
            }

            if (AddedEntries.TryGetValue(__instance, out PanelEntries existing)
                && entries.Contains(existing.ScaleEntry)
                && entries.Contains(existing.GiantEntry)
                && existing.ScaleEntry.refId == ScaleEntryMarker
                && existing.GiantEntry.refId == GiantEntryMarker)
            {
                existing.ScaleEntry.valueString = GetVegetationScaleText(planet, settings);
                existing.GiantEntry.valueString = GetGiantVegetationCount(planet, settings).ToString();
                return;
            }

            // Keep the vanilla observation-level hint last so its dynamic height logic remains valid.
            if (___tipEntry != null)
            {
                entries.Remove(___tipEntry);
            }

            UIResAmountEntry scaleEntry = AddEntry(
                __instance,
                entries,
                GetLabel("植物倍数", "Vegetation scale"),
                GetVegetationScaleText(planet, settings),
                ScaleEntryMarker);
            UIResAmountEntry giantEntry = AddEntry(
                __instance,
                entries,
                GetLabel("巨型植被", "Giant vegetation"),
                GetGiantVegetationCount(planet, settings).ToString(),
                GiantEntryMarker);

            if (___tipEntry != null)
            {
                ___tipEntry.SetIndex(entries.Count);
                entries.Add(___tipEntry);
            }

            AddedEntries[__instance] = new PanelEntries(scaleEntry, giantEntry);
            count += 2;
        }

        private static UIResAmountEntry AddEntry(
            UIPlanetDetail panel,
            ICollection<UIResAmountEntry> entries,
            string label,
            string value,
            int marker)
        {
            UIResAmountEntry entry = (UIResAmountEntry)getEntryMethod.Invoke(panel, null);
            entry.SetInfo(
                entries.Count,
                label,
                null,
                string.Empty,
                highlightLabel: false,
                highlightValue: false,
                string.Empty);
            entry.valueString = value;
            entry.refId = marker;
            entries.Add(entry);
            return entry;
        }

        internal static string GetVegetationScaleText(
            PlanetData planet,
            DistributionSettings distributionSettings)
        {
            if (!PlanetCanContainVegetation(planet))
            {
                return "0x";
            }

            PlanetVegetationProfile profile = VegetationDistribution.CreateProfile(
                planet.seed,
                planet.id,
                distributionSettings);
            if (profile.Mode == VegetationSizeMode.TriplePeak)
            {
                return FormatMultiplier(profile.FirstPeak)
                    + "/"
                    + FormatMultiplier(profile.SecondPeak)
                    + "/"
                    + FormatMultiplier(profile.ThirdPeak)
                    + "x";
            }

            return FormatMultiplier(profile.FirstPeak) + "x";
        }

        internal static int GetGiantVegetationCount(
            PlanetData planet,
            DistributionSettings distributionSettings)
        {
            if (!PlanetCanContainVegetation(planet)
                || !VegetationDistribution.ShouldGenerateGiantVegetation(
                    planet.seed,
                    planet.id,
                    distributionSettings))
            {
                return 0;
            }

            int configuredCount = VegetationDistribution.GetGiantVegetationCount(
                planet.seed,
                planet.id,
                distributionSettings);
            int loadedVegetationCount = CountLoadedVegetation(planet);
            return loadedVegetationCount >= 0
                ? Math.Min(configuredCount, loadedVegetationCount)
                : configuredCount;
        }

        private static int CountLoadedVegetation(PlanetData planet)
        {
            if (planet.factory?.vegePool != null)
            {
                return CountValidVegetation(
                    planet.factory.vegePool,
                    planet.factory.vegeCursor);
            }

            if (planet.data?.vegePool != null)
            {
                return CountValidVegetation(
                    planet.data.vegePool,
                    planet.data.vegeCursor);
            }

            return -1;
        }

        private static int CountValidVegetation(VegeData[] pool, int cursor)
        {
            int count = 0;
            int limit = Math.Min(cursor, pool.Length);
            for (int vegetationId = 1; vegetationId < limit; vegetationId++)
            {
                if (pool[vegetationId].id == vegetationId)
                {
                    count++;
                }
            }

            return count;
        }

        private static bool PlanetCanContainVegetation(PlanetData planet)
        {
            if (planet == null || planet.type == EPlanetType.Gas)
            {
                return false;
            }

            int loadedCount = CountLoadedVegetation(planet);
            if (loadedCount >= 0)
            {
                return loadedCount > 0;
            }

            ThemeProto theme = LDB.themes?.Select(planet.theme);
            return theme == null
                || HasEntries(theme.Vegetables0)
                || HasEntries(theme.Vegetables1)
                || HasEntries(theme.Vegetables2)
                || HasEntries(theme.Vegetables3)
                || HasEntries(theme.Vegetables4)
                || HasEntries(theme.Vegetables5);
        }

        private static bool HasEntries(int[] values)
        {
            return values != null && values.Length > 0;
        }

        private static string FormatMultiplier(float multiplier)
        {
            return multiplier.ToString("0.#");
        }

        private static string GetLabel(string chinese, string english)
        {
            return Localization.isZHCN ? chinese : english;
        }

        private sealed class PanelEntries
        {
            internal PanelEntries(UIResAmountEntry scaleEntry, UIResAmountEntry giantEntry)
            {
                ScaleEntry = scaleEntry;
                GiantEntry = giantEntry;
            }

            internal UIResAmountEntry ScaleEntry { get; }

            internal UIResAmountEntry GiantEntry { get; }
        }
    }
}
