using System;
using System.Reflection;
using HarmonyLib;

namespace DSPVegetationScale
{
    internal static class EmbeddedPreservationPatches
    {
        internal const string StandalonePluginGuid = "Zincon.DSPPreserveVegetation";

        [ThreadStatic]
        private static bool reducingPlayerCollisionDamage;

        internal static void Apply(Harmony harmony)
        {
            Type collisionType = AccessTools.TypeByName("UnityEngine.Collision");
            if (collisionType == null)
            {
                throw new TypeLoadException("UnityEngine.Collision was not found.");
            }

            MethodInfo collisionHandler = AccessTools.Method(
                typeof(PlayerController),
                "HandleCollision",
                new[] { collisionType, typeof(bool) });
            if (collisionHandler == null
                || collisionHandler.ReturnType != typeof(void)
                || !collisionHandler.IsPrivate)
            {
                throw new MissingMethodException(
                    "PlayerController.HandleCollision(UnityEngine.Collision, bool) has changed.");
            }

            MethodInfo damageGroundObject = AccessTools.Method(
                typeof(SkillSystem),
                nameof(SkillSystem.DamageGroundObjectByLocalCaster),
                new[]
                {
                    typeof(PlanetFactory),
                    typeof(int),
                    typeof(int),
                    typeof(SkillTargetLocal).MakeByRefType(),
                    typeof(SkillTargetLocal).MakeByRefType()
                });
            if (damageGroundObject == null)
            {
                throw new MissingMethodException(
                    "SkillSystem.DamageGroundObjectByLocalCaster signature has changed.");
            }

            harmony.Patch(
                collisionHandler,
                prefix: new HarmonyMethod(
                    typeof(EmbeddedPreservationPatches),
                    nameof(BeforePlayerCollision))
                {
                    priority = Priority.First
                },
                finalizer: new HarmonyMethod(
                    typeof(EmbeddedPreservationPatches),
                    nameof(AfterPlayerCollision))
                {
                    priority = Priority.Last
                });
            harmony.Patch(
                damageGroundObject,
                prefix: new HarmonyMethod(
                    typeof(EmbeddedPreservationPatches),
                    nameof(ReducePlayerCollisionDamage))
                {
                    priority = Priority.Last
                });
            EmbeddedBuildingVegetationPatch.Apply(harmony);
        }

        private static void BeforePlayerCollision(out bool __state)
        {
            __state = reducingPlayerCollisionDamage;
            reducingPlayerCollisionDamage = true;
        }

        private static Exception AfterPlayerCollision(Exception __exception, bool __state)
        {
            reducingPlayerCollisionDamage = __state;
            return __exception;
        }

        private static void ReducePlayerCollisionDamage(
            [HarmonyArgument(1)] ref int damage)
        {
            if (!reducingPlayerCollisionDamage)
            {
                return;
            }

            float multiplier = ModConfig.PlayerCollisionDamageMultiplier;
            damage = multiplier <= 0f
                ? 0
                : Math.Max(1, (int)Math.Ceiling(damage * multiplier));
        }
    }
}
