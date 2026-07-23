using System;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace DSPVegetationScale
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInProcess("DSPGAME.exe")]
    [BepInDependency("Zincon.DSPNormalModeVegetation", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInIncompatibility(EmbeddedPreservationPatches.StandalonePluginGuid)]
    [BepInDependency("Zincon.DSPAddPlanetMoon2Patch", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("dsp.galactic-scale.2", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "Zincon.DSPVegetationScale";
        public const string PluginName = "Giant Plants";
        public const string PluginVersion = "1.5.2";

        private Harmony generationHarmony;
        private Harmony migrationHarmony;
        private Harmony colliderHarmony;
        private Harmony preservationHarmony;
        private Harmony planetInfoHarmony;

        private void Awake()
        {
            DistributionSettings settings;
            try
            {
                settings = ModConfig.Bind(Config);
            }
            catch (Exception exception)
            {
                Logger.LogError("Failed to load vegetation scale configuration.\n" + exception);
                return;
            }

            try
            {
                generationHarmony = new Harmony(PluginGuid + ".Generation");
                int patchedGenerators = VegetationGenerationPatches.Apply(
                    generationHarmony,
                    settings);
                Logger.LogInfo(
                    $"Vegetation scaling enabled for {patchedGenerators} generators; " +
                    "regular vegetation is capped at 7x and giant vegetation at 15x.");
            }
            catch (Exception exception)
            {
                generationHarmony?.UnpatchSelf();
                generationHarmony = null;
                Logger.LogError("Failed to enable vegetation size distributions.\n" + exception);
            }

            try
            {
                migrationHarmony = new Harmony(PluginGuid + ".Migration");
                ExistingVegetationMigration.Apply(
                    migrationHarmony,
                    settings,
                    Config);
                Logger.LogInfo("Existing-save vegetation migration enabled.");
            }
            catch (Exception exception)
            {
                migrationHarmony?.UnpatchSelf();
                migrationHarmony = null;
                Logger.LogError("Failed to enable existing-save vegetation migration.\n" + exception);
            }

            try
            {
                colliderHarmony = new Harmony(PluginGuid + ".Colliders");
                VegetationColliderPatches.Apply(colliderHarmony);
                Logger.LogInfo(
                    "Relaxed prototype vegetation colliders enabled; player collider scale is capped at " +
                    $"{ModConfig.MaximumPlayerColliderScale:0.##}x.");
            }
            catch (Exception exception)
            {
                colliderHarmony?.UnpatchSelf();
                colliderHarmony = null;
                Logger.LogError("Failed to enable scale-aware vegetation colliders.\n" + exception);
            }

            try
            {
                bool standalonePreservationLoaded = Chainloader.PluginInfos.ContainsKey(
                    EmbeddedPreservationPatches.StandalonePluginGuid);
                preservationHarmony = new Harmony(PluginGuid + ".Preservation");
                EmbeddedPreservationPatches.Apply(preservationHarmony);
                if (standalonePreservationLoaded)
                {
                    new Harmony(EmbeddedPreservationPatches.StandalonePluginGuid).UnpatchSelf();
                    Logger.LogInfo(
                        "Standalone DSP Preserve Vegetation detected; its patches were replaced " +
                        "by the embedded scale-aware implementation.");
                }
                Logger.LogInfo(
                    "Embedded vegetation preservation and physical building clearing enabled.");
            }
            catch (Exception exception)
            {
                preservationHarmony?.UnpatchSelf();
                preservationHarmony = null;
                Logger.LogError("Failed to enable embedded vegetation preservation.\n" + exception);
            }

            try
            {
                planetInfoHarmony = new Harmony(PluginGuid + ".PlanetInfo");
                PlanetInfoUiPatches.Apply(planetInfoHarmony, settings);
                Logger.LogInfo("Planet information vegetation rows enabled.");
            }
            catch (Exception exception)
            {
                planetInfoHarmony?.UnpatchSelf();
                planetInfoHarmony = null;
                Logger.LogError("Failed to add vegetation details to the planet information panel.\n" + exception);
            }
        }

        private void OnDestroy()
        {
            generationHarmony?.UnpatchSelf();
            migrationHarmony?.UnpatchSelf();
            colliderHarmony?.UnpatchSelf();
            preservationHarmony?.UnpatchSelf();
            planetInfoHarmony?.UnpatchSelf();
            generationHarmony = null;
            migrationHarmony = null;
            colliderHarmony = null;
            preservationHarmony = null;
            planetInfoHarmony = null;
        }
    }
}
