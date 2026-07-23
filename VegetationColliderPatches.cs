using System;
using System.Reflection;
using HarmonyLib;

namespace DSPVegetationScale
{
    internal static class VegetationColliderPatches
    {
        internal static void Apply(Harmony harmony)
        {
            MethodInfo addCollider = AccessTools.Method(
                typeof(PlanetPhysics),
                nameof(PlanetPhysics.AddColliderData),
                new[] { typeof(ColliderData) });
            if (addCollider == null || addCollider.ReturnType != typeof(int))
            {
                throw new MissingMethodException("PlanetPhysics.AddColliderData(ColliderData) has changed.");
            }

            harmony.Patch(
                addCollider,
                prefix: new HarmonyMethod(
                    typeof(VegetationColliderPatches),
                    nameof(PrepareVegetationColliderPrefix))
                {
                    priority = Priority.Last
                });
        }

        private static bool PrepareVegetationColliderPrefix(
            PlanetPhysics __instance,
            [HarmonyArgument(0)] ref ColliderData collider)
        {
            if (collider.objType != EObjectType.Vegetable)
            {
                return true;
            }

            PlanetFactory factory = __instance.planet?.factory;
            int vegetationId = collider.objId;
            if (factory?.vegePool == null
                || vegetationId <= 0
                || vegetationId >= factory.vegePool.Length
                || factory.vegePool[vegetationId].id != vegetationId)
            {
                return true;
            }

            if (ModConfig.DisablePlayerVegetationCollision
                && collider.usage == EColliderUsage.Physics)
            {
                collider.idType = (collider.idType & ~0x60000000)
                    | ((int)EColliderUsage.Through << 29);
                return true;
            }

            if (collider.usage != EColliderUsage.Physics)
            {
                return true;
            }

            ColliderData boundBeforeCorrection = collider;
            VegetationColliderGeometry.LimitPhysicsColliderScale(
                boundBeforeCorrection,
                factory.vegePool[vegetationId].scl,
                ModConfig.MaximumPlayerColliderScale,
                ref collider);
            return true;
        }
    }
}
