using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DSPVegetationScale
{
    internal static class EmbeddedBuildingVegetationPatch
    {
        [ThreadStatic]
        private static BuildCollisionContext pendingBuild;

        [ThreadStatic]
        private static int[] candidateVegetationIds;

        internal static void Apply(Harmony harmony)
        {
            MethodInfo buildFinally = RequireMethod(
                typeof(PlanetFactory),
                "BuildFinally",
                new[] { typeof(Player), typeof(int), typeof(bool), typeof(bool) });
            MethodInfo flattenTerrain = RequireMethod(
                typeof(PlanetFactory),
                "FlattenTerrain",
                new[]
                {
                    typeof(Vector3), typeof(Quaternion), typeof(Bounds), typeof(float), typeof(float),
                    typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(Bounds)
                });
            harmony.Patch(
                buildFinally,
                prefix: PatchMethod(nameof(BeforeBuildFinally)),
                finalizer: PatchMethod(nameof(AfterBuildFinally)));
            harmony.Patch(
                flattenTerrain,
                prefix: PatchMethod(nameof(BeforeFlattenTerrain)),
                postfix: PatchMethod(nameof(AfterFlattenTerrain)));
        }

        private static HarmonyMethod PatchMethod(string name)
        {
            return new HarmonyMethod(AccessTools.Method(typeof(EmbeddedBuildingVegetationPatch), name));
        }

        private static MethodInfo RequireMethod(Type type, string name, Type[] parameters)
        {
            MethodInfo method = AccessTools.Method(type, name, parameters);
            if (method == null)
            {
                throw new MissingMethodException(type.FullName, name);
            }

            return method;
        }

        private static void BeforeBuildFinally(
            PlanetFactory __instance,
            int prebuildId,
            bool flattenTerrain,
            out BuildCollisionContext __state)
        {
            __state = pendingBuild;
            pendingBuild = flattenTerrain
                ? CreateBuildContext(__instance, prebuildId)
                : null;
        }

        private static Exception AfterBuildFinally(Exception __exception, BuildCollisionContext __state)
        {
            pendingBuild = __state;
            return __exception;
        }

        private static void BeforeFlattenTerrain(
            PlanetFactory __instance,
            ref Bounds removeVegeBound,
            out BuildCollisionContext __state)
        {
            __state = pendingBuild != null && pendingBuild.Factory == __instance
                ? pendingBuild
                : null;
            if (__state != null)
            {
                removeVegeBound = new Bounds(
                    new Vector3(1000000f, 1000000f, 1000000f),
                    new Vector3(0.002f, 0.002f, 0.002f));
            }
        }

        private static void AfterFlattenTerrain(bool emitEffects, BuildCollisionContext __state)
        {
            __state?.RemoveOverlappingVegetation(emitEffects, GetCandidateBuffer());
        }

        private static int[] GetCandidateBuffer()
        {
            if (candidateVegetationIds == null)
            {
                candidateVegetationIds = new int[16384];
            }

            return candidateVegetationIds;
        }

        private static BuildCollisionContext CreateBuildContext(PlanetFactory factory, int prebuildId)
        {
            if (prebuildId <= 0 || prebuildId >= factory.prebuildPool.Length)
            {
                return null;
            }

            PrebuildData prebuild = factory.prebuildPool[prebuildId];
            if (prebuild.id != prebuildId)
            {
                return null;
            }

            ModelProto model = LDB.models.modelArray[prebuild.modelIndex];
            PrefabDesc descriptor = model?.prefabDesc ?? LDB.items.Select(prebuild.protoId)?.prefabDesc;
            if (descriptor?.colliders == null)
            {
                return new BuildCollisionContext(factory, new ColliderData[0]);
            }

            List<ColliderData> colliders = new List<ColliderData>(descriptor.colliders.Length);
            for (int i = 0; i < descriptor.colliders.Length; i++)
            {
                ColliderData source = descriptor.colliders[i];
                if (source.idType == 0 || source.usage != EColliderUsage.Physics)
                {
                    continue;
                }

                colliders.Add(descriptor.isInserter
                    ? BindInserterCollider(source, prebuild)
                    : source.BindToObject(0, 0, EObjectType.None, prebuild.pos, prebuild.rot));
            }

            return new BuildCollisionContext(factory, colliders.ToArray());
        }

        private static ColliderData BindInserterCollider(ColliderData source, PrebuildData prebuild)
        {
            Vector3 position = Vector3.Lerp(prebuild.pos, prebuild.pos2, 0.5f);
            Vector3 up = (prebuild.rot * Vector3.up + prebuild.rot2 * Vector3.up).normalized;
            Quaternion rotation = Quaternion.LookRotation(prebuild.pos2 - prebuild.pos, up);
            source.ext = new Vector3(
                source.ext.x,
                source.ext.y,
                Vector3.Distance(prebuild.pos2, prebuild.pos) * 0.5f + source.ext.z);
            return source.BindToObject(0, 0, EObjectType.None, position, rotation);
        }

        private sealed class BuildCollisionContext
        {
            internal readonly PlanetFactory Factory;
            private readonly ColliderData[] buildingColliders;
            private readonly Vector3 center;
            private readonly float searchRadius;

            internal BuildCollisionContext(PlanetFactory factory, ColliderData[] colliders)
            {
                Factory = factory;
                buildingColliders = colliders;
                center = colliders.Length > 0 ? GetCenter(colliders) : Vector3.zero;
                searchRadius = GetSearchRadius(colliders, center);
            }

            internal void RemoveOverlappingVegetation(bool emitEffects, int[] candidateIds)
            {
                if (buildingColliders.Length == 0)
                {
                    return;
                }

                int count = Factory.planet.physics.nearColliderLogic.GetVegetablesInAreaNonAlloc(
                    center,
                    searchRadius,
                    candidateIds);
                for (int i = 0; i < count; i++)
                {
                    int vegetationId = candidateIds[i];
                    if (!OverlapsVegetation(vegetationId))
                    {
                        continue;
                    }

                    ref VegeData vegetation = ref Factory.vegePool[vegetationId];
                    EmitRemovalEffects(emitEffects, vegetation);
                    Factory.RemoveVegeWithComponents(vegetationId);
                }
            }

            private bool OverlapsVegetation(int vegetationId)
            {
                if (vegetationId <= 0
                    || vegetationId >= Factory.vegePool.Length
                    || Factory.vegePool[vegetationId].id != vegetationId
                    || Factory.vegePool[vegetationId].protoId >= 9999)
                {
                    return false;
                }

                VegeData vegetation = Factory.vegePool[vegetationId];
                VegeProto prototype = LDB.veges.Select(vegetation.protoId);
                ColliderData[] sourceColliders = prototype?.prefabDesc?.colliders;
                if (sourceColliders != null)
                {
                    for (int i = 0; i < sourceColliders.Length; i++)
                    {
                        ColliderData source = sourceColliders[i];
                        if (source.idType == 0 || source.usage != EColliderUsage.Physics)
                        {
                            continue;
                        }

                        ColliderData collider = source.BindToObject(
                            vegetationId,
                            0,
                            EObjectType.Vegetable,
                            vegetation.pos,
                            vegetation.rot,
                            vegetation.scl);
                        ColliderData boundBeforeCorrection = collider;
                        VegetationColliderGeometry.CorrectScaledRadius(
                            boundBeforeCorrection,
                            vegetation.scl,
                            ref collider);
                        if (OverlapsAnyBuilding(collider))
                        {
                            return true;
                        }
                    }
                }

                return false;
            }

            private bool OverlapsAnyBuilding(ColliderData vegetationCollider)
            {
                for (int i = 0; i < buildingColliders.Length; i++)
                {
                    if (DSPPreserveVegetation.ColliderIntersection.Overlaps(
                        buildingColliders[i],
                        vegetationCollider))
                    {
                        return true;
                    }
                }

                return false;
            }

            private void EmitRemovalEffects(bool emitEffects, VegeData vegetation)
            {
                if (!emitEffects
                    || GameMain.gameTick <= 0
                    || Factory.gameData.localLoadedPlanetFactory != Factory)
                {
                    return;
                }

                VegeProto prototype = LDB.veges.Select(vegetation.protoId);
                if (prototype == null)
                {
                    return;
                }

                VFEffectEmitter.Emit(prototype.MiningEffect, vegetation.pos, vegetation.rot);
                VFAudio.Create(
                    prototype.MiningAudio,
                    null,
                    vegetation.pos,
                    play: true,
                    1,
                    -1,
                    -1L);
            }

            private static Vector3 GetCenter(ColliderData[] colliders)
            {
                Vector3 result = Vector3.zero;
                for (int i = 0; i < colliders.Length; i++)
                {
                    result += colliders[i].pos;
                }

                return result / colliders.Length;
            }

            private static float GetSearchRadius(ColliderData[] colliders, Vector3 origin)
            {
                float result = 0.1f;
                for (int i = 0; i < colliders.Length; i++)
                {
                    ColliderData collider = colliders[i];
                    float radius = collider.shape == EColliderShape.Sphere
                        ? collider.radius
                        : collider.ext.magnitude + collider.radius;
                    result = Mathf.Max(result, Vector3.Distance(origin, collider.pos) + radius);
                }

                return result + DistributionSettings.GiantHardMaximumMultiplier;
            }
        }
    }
}
