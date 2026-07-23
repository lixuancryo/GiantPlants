using System;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

internal static class PatchVerifier
{
    private const string HarmonyId = "Zincon.DSPVegetationScale.PatchVerifier";
    private const string ColliderHarmonyId = HarmonyId + ".Colliders";
    private const string PreservationHarmonyId = HarmonyId + ".Preservation";
    private const string PlanetInfoHarmonyId = HarmonyId + ".PlanetInfo";
    private static string gameManagedDirectory;
    private static string bepInExCoreDirectory;

    private static int Main(string[] args)
    {
        if (args.Length != 2)
        {
            Console.Error.WriteLine("Usage: PatchVerifier.exe <game-dir> <bepinex-core-dir>");
            return 2;
        }

        gameManagedDirectory = Path.Combine(args[0], "DSPGAME_Data", "Managed");
        bepInExCoreDirectory = args[1];
        AppDomain.CurrentDomain.AssemblyResolve += ResolveAssembly;

        try
        {
            return RunVerification();
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
        finally
        {
            new Harmony(HarmonyId).UnpatchSelf();
            new Harmony(ColliderHarmonyId).UnpatchSelf();
            new Harmony(PreservationHarmonyId).UnpatchSelf();
            new Harmony(PlanetInfoHarmonyId).UnpatchSelf();
        }
    }

    private static int RunVerification()
    {
        Assembly gameAssembly = typeof(VegeData).Assembly;
        Assembly modAssembly = Assembly.LoadFrom(
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DSPVegetationScale.dll"));
        VerifyLegacyConfigMigration(modAssembly);

        Type settingsType = modAssembly.GetType(
            "DSPVegetationScale.DistributionSettings",
            throwOnError: true);
        object settings = settingsType
            .GetMethod("CreateDefaults", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, null);
        VerifyGiantVegetationApplicator(modAssembly, settingsType);
        VerifyPlanetInfoPatches(modAssembly, settings);
        Type patchType = modAssembly.GetType(
            "DSPVegetationScale.VegetationGenerationPatches",
            throwOnError: true);
        MethodInfo applyMethod = patchType.GetMethod(
            "Apply",
            BindingFlags.Static | BindingFlags.NonPublic);

        Harmony harmony = new Harmony(HarmonyId);
        int generatorCount = (int)applyMethod.Invoke(null, new[] { harmony, settings });
        if (generatorCount < 15)
        {
            throw new InvalidOperationException(
                $"Expected at least 15 vanilla vegetation generators, found {generatorCount}.");
        }

        Type rawDataType = gameAssembly.GetType("PlanetRawData", throwOnError: true);
        Type vegetationType = gameAssembly.GetType("VegeData", throwOnError: true);
        MethodInfo addVegetation = rawDataType.GetMethod(
            "AddVegeData",
            BindingFlags.Instance | BindingFlags.Public,
            null,
            new[] { vegetationType },
            null);
        Patches addPatches = Harmony.GetPatchInfo(addVegetation);
        if (addPatches == null || !addPatches.Prefixes.Any(patch => patch.owner == HarmonyId))
        {
            string owners = addPatches == null
                ? "<none>"
                : string.Join(", ", addPatches.Prefixes.Select(patch => patch.owner));
            throw new InvalidOperationException(
                "PlanetRawData.AddVegeData prefix was not applied. Owners: " + owners);
        }

        Type baseAlgorithm = gameAssembly.GetType("PlanetAlgorithm", throwOnError: true);
        int verifiedGenerators = 0;
        foreach (Type type in GetLoadableTypes(gameAssembly).Where(baseAlgorithm.IsAssignableFrom))
        {
            MethodInfo method = type.GetMethod(
                "GenerateVegetables",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
                null,
                Type.EmptyTypes,
                null);
            if (method == null || method.IsAbstract)
            {
                continue;
            }

            Patches patches = Harmony.GetPatchInfo(method);
            if (patches == null
                || !patches.Prefixes.Any(patch => patch.owner == HarmonyId)
                || !patches.Finalizers.Any(patch => patch.owner == HarmonyId))
            {
                throw new InvalidOperationException($"Generation context patch missing from {type.FullName}.");
            }

            verifiedGenerators++;
        }

        if (verifiedGenerators != generatorCount)
        {
            throw new InvalidOperationException(
                $"Verified {verifiedGenerators} game generators, but Apply reported {generatorCount}.");
        }

        VerifyColliderPatches(modAssembly);
        VerifyMigrationTargets(modAssembly, gameAssembly);
        VerifyPreservationPatches(modAssembly, gameAssembly);

        Console.WriteLine(
            $"Verified planet-info rows, giant vegetation, generation, existing-save migration, relaxed colliders, 0.1x damage, embedded preservation, " +
            $"and {verifiedGenerators} vegetation generator contexts.");
        return 0;
    }

    private static void VerifyPlanetInfoPatches(Assembly modAssembly, object settings)
    {
        Type patchType = modAssembly.GetType(
            "DSPVegetationScale.PlanetInfoUiPatches",
            throwOnError: true);
        MethodInfo apply = patchType.GetMethod(
            "Apply",
            BindingFlags.Static | BindingFlags.NonPublic);
        apply.Invoke(null, new object[] { new Harmony(PlanetInfoHarmonyId), settings });

        MethodInfo setResCount = typeof(UIPlanetDetail).GetMethod(
            "SetResCount",
            BindingFlags.Instance | BindingFlags.Public,
            null,
            new[] { typeof(int) },
            null);
        Patches patches = Harmony.GetPatchInfo(setResCount);
        if (patches == null
            || !patches.Prefixes.Any(patch => patch.owner == PlanetInfoHarmonyId))
        {
            throw new InvalidOperationException(
                "Planet information vegetation rows were not patched.");
        }

        MethodInfo getScaleText = patchType.GetMethod(
            "GetVegetationScaleText",
            BindingFlags.Static | BindingFlags.NonPublic);
        MethodInfo getGiantCount = patchType.GetMethod(
            "GetGiantVegetationCount",
            BindingFlags.Static | BindingFlags.NonPublic);
        Type distributionType = modAssembly.GetType(
            "DSPVegetationScale.VegetationDistribution",
            throwOnError: true);
        MethodInfo createProfile = distributionType.GetMethod(
            "CreateProfile",
            BindingFlags.Static | BindingFlags.NonPublic);
        MethodInfo shouldGenerateGiants = distributionType.GetMethod(
            "ShouldGenerateGiantVegetation",
            BindingFlags.Static | BindingFlags.NonPublic);
        PropertyInfo modeProperty = modAssembly.GetType(
                "DSPVegetationScale.PlanetVegetationProfile",
                throwOnError: true)
            .GetProperty("Mode", BindingFlags.Instance | BindingFlags.NonPublic);

        PlanetData triplePlanet = null;
        PlanetData nonGiantPlanet = null;
        for (int seed = 1; seed < 10000 && (triplePlanet == null || nonGiantPlanet == null); seed++)
        {
            PlanetData candidate = new PlanetData
            {
                seed = seed,
                id = seed + 3000,
                type = EPlanetType.Desert
            };
            object profile = createProfile.Invoke(
                null,
                new object[] { candidate.seed, candidate.id, settings });
            if ((int)modeProperty.GetValue(profile) == 2)
            {
                triplePlanet = candidate;
            }

            bool hasGiants = (bool)shouldGenerateGiants.Invoke(
                null,
                new object[] { candidate.seed, candidate.id, settings });
            if (!hasGiants)
            {
                nonGiantPlanet = candidate;
            }
        }

        AddLoadedVegetation(triplePlanet);
        AddLoadedVegetation(nonGiantPlanet);
        string tripleText = (string)getScaleText.Invoke(
            null,
            new object[] { triplePlanet, settings });
        if (tripleText.Count(character => character == '/') != 2
            || !tripleText.EndsWith("x", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Triple-peak planet information scale format is invalid: " + tripleText);
        }

        int nonGiantCount = (int)getGiantCount.Invoke(
            null,
            new object[] { nonGiantPlanet, settings });
        if (nonGiantCount != 0)
        {
            throw new InvalidOperationException(
                "A non-giant planet did not display a giant vegetation count of 0.");
        }

        PlanetData gasPlanet = new PlanetData
        {
            seed = 1234,
            id = 4321,
            type = EPlanetType.Gas
        };
        string gasScale = (string)getScaleText.Invoke(
            null,
            new object[] { gasPlanet, settings });
        int gasGiantCount = (int)getGiantCount.Invoke(
            null,
            new object[] { gasPlanet, settings });
        if (gasScale != "0x" || gasGiantCount != 0)
        {
            throw new InvalidOperationException(
                $"Gas planet vegetation display mismatch: {gasScale}, {gasGiantCount}.");
        }
    }

    private static void AddLoadedVegetation(PlanetData planet)
    {
        planet.data = new PlanetRawData(1);
        planet.data.vegePool[1] = new VegeData
        {
            id = 1,
            protoId = 1,
            pos = Vector3.up,
            scl = Vector3.one
        };
        planet.data.vegeCursor = 2;
    }

    private static void VerifyGiantVegetationApplicator(Assembly modAssembly, Type settingsType)
    {
        ConstructorInfo settingsConstructor = settingsType.GetConstructors(
            BindingFlags.Instance | BindingFlags.NonPublic).Single();
        object settings = settingsConstructor.Invoke(new object[]
        {
            3.5f, 5f,
            2.5f, 3.5f,
            1f, 1.5f,
            2.5f, 3.5f,
            4.75f, 6f,
            1f,
            5,
            15,
            15f,
            15f
        });
        object legacySettings = settingsConstructor.Invoke(new object[]
        {
            3.5f, 5f,
            2.5f, 3.5f,
            1f, 1.5f,
            2.5f, 3.5f,
            4.75f, 6f,
            1f,
            5,
            15,
            5f,
            7f
        });
        Type distributionType = modAssembly.GetType(
            "DSPVegetationScale.VegetationDistribution",
            throwOnError: true);
        MethodInfo createProfile = distributionType.GetMethod(
            "CreateProfile",
            BindingFlags.Static | BindingFlags.NonPublic);
        MethodInfo createPlantKey = distributionType.GetMethod(
            "CreatePlantKey",
            BindingFlags.Static | BindingFlags.NonPublic);
        MethodInfo sampleMultiplier = distributionType.GetMethod(
            "SampleMultiplier",
            BindingFlags.Static | BindingFlags.NonPublic);
        MethodInfo getGiantCount = distributionType.GetMethod(
            "GetGiantVegetationCount",
            BindingFlags.Static | BindingFlags.NonPublic);
        Type profileType = modAssembly.GetType(
            "DSPVegetationScale.PlanetVegetationProfile",
            throwOnError: true);
        PropertyInfo modeProperty = profileType.GetProperty(
            "Mode",
            BindingFlags.Instance | BindingFlags.NonPublic);

        int planetSeed = 1;
        int planetId = 2001;
        object profile = null;
        for (; planetSeed < 10000; planetSeed++)
        {
            profile = createProfile.Invoke(null, new object[] { planetSeed, planetId, settings });
            if ((int)modeProperty.GetValue(profile) == 1)
            {
                break;
            }
        }

        const int vegetationCount = 40;
        VegeData[] pool = new VegeData[vegetationCount + 1];
        Vector3[] originalScales = new Vector3[pool.Length];
        Vector3[] normallyScaled = new Vector3[pool.Length];
        for (int vegetationId = 1; vegetationId <= vegetationCount; vegetationId++)
        {
            Vector3 position = new Vector3(
                vegetationId * 0.71f,
                vegetationId * -0.43f,
                200f + vegetationId * 0.17f);
            short prototypeId = (short)(vegetationId % 20 + 1);
            uint plantKey = (uint)createPlantKey.Invoke(null, new object[]
            {
                planetSeed,
                planetId,
                vegetationId,
                (int)prototypeId,
                position.x,
                position.y,
                position.z
            });
            float normalMultiplier = (float)sampleMultiplier.Invoke(
                null,
                new[] { profile, (object)plantKey });
            Vector3 originalScale = new Vector3(
                0.8f + vegetationId * 0.003f,
                1.1f + vegetationId * 0.002f,
                0.9f + vegetationId * 0.004f);
            originalScales[vegetationId] = originalScale;
            normallyScaled[vegetationId] = originalScale * normalMultiplier;
            pool[vegetationId] = new VegeData
            {
                id = vegetationId,
                protoId = prototypeId,
                pos = position,
                scl = normallyScaled[vegetationId]
            };
        }

        PlanetData planet = new PlanetData { seed = planetSeed, id = planetId };
        Type applicatorType = modAssembly.GetType(
            "DSPVegetationScale.GiantVegetationApplicator",
            throwOnError: true);
        MethodInfo apply = applicatorType.GetMethod(
            "Apply",
            BindingFlags.Static | BindingFlags.NonPublic);
        int appliedCount = (int)apply.Invoke(
            null,
            new object[] { planet, pool, pool.Length, settings });
        int expectedCount = (int)getGiantCount.Invoke(
            null,
            new object[] { planetSeed, planetId, settings });
        if (appliedCount != expectedCount)
        {
            throw new InvalidOperationException(
                $"Expected {expectedCount} giant plants, applied {appliedCount}.");
        }

        int changedCount = 0;
        for (int vegetationId = 1; vegetationId <= vegetationCount; vegetationId++)
        {
            if ((pool[vegetationId].scl - normallyScaled[vegetationId]).sqrMagnitude < 0.000001f)
            {
                continue;
            }

            changedCount++;
            Vector3 originalScale = originalScales[vegetationId];
            Vector3 finalScale = pool[vegetationId].scl;
            AssertNear(15f, finalScale.x / originalScale.x, "giant final x multiplier");
            AssertNear(15f, finalScale.y / originalScale.y, "giant final y multiplier");
            AssertNear(15f, finalScale.z / originalScale.z, "giant final z multiplier");
        }

        if (changedCount != expectedCount)
        {
            throw new InvalidOperationException(
                $"Expected exactly {expectedCount} uniquely changed plants, found {changedCount}.");
        }

        int repeatedCount = (int)apply.Invoke(
            null,
            new object[] { planet, pool, pool.Length, settings });
        if (repeatedCount != 0)
        {
            throw new InvalidOperationException("The same planet received giant vegetation twice.");
        }

        VegeData[] legacyPool = (VegeData[])pool.Clone();
        for (int vegetationId = 1; vegetationId <= vegetationCount; vegetationId++)
        {
            legacyPool[vegetationId].scl = normallyScaled[vegetationId];
        }

        PlanetData legacyPlanet = new PlanetData { seed = planetSeed, id = planetId };
        int legacyCount = (int)apply.Invoke(
            null,
            new object[] { legacyPlanet, legacyPool, legacyPool.Length, legacySettings });
        if (legacyCount != expectedCount)
        {
            throw new InvalidOperationException(
                $"Expected {expectedCount} legacy giant plants, applied {legacyCount}.");
        }

        VegeData[] loadedLegacyPool = (VegeData[])legacyPool.Clone();
        PlanetData loadedLegacyPlanet = new PlanetData { seed = planetSeed, id = planetId };
        MethodInfo upgradeLegacy = applicatorType.GetMethod(
            "UpgradeLegacyMultipliers",
            BindingFlags.Static | BindingFlags.NonPublic);
        int upgradedCount = (int)upgradeLegacy.Invoke(
            null,
            new object[]
            {
                loadedLegacyPlanet,
                loadedLegacyPool,
                loadedLegacyPool.Length,
                settings
            });
        if (upgradedCount != expectedCount)
        {
            throw new InvalidOperationException(
                $"Expected {expectedCount} upgraded legacy giant plants, upgraded {upgradedCount}.");
        }

        int fifteenTimesCount = 0;
        for (int vegetationId = 1; vegetationId <= vegetationCount; vegetationId++)
        {
            float finalMultiplier = loadedLegacyPool[vegetationId].scl.x
                / originalScales[vegetationId].x;
            if (Math.Abs(finalMultiplier - 15f) < 0.0001f)
            {
                fifteenTimesCount++;
            }
        }

        if (fifteenTimesCount != expectedCount)
        {
            throw new InvalidOperationException(
                $"Expected {expectedCount} legacy plants at 15x after migration, found {fifteenTimesCount}.");
        }
    }

    private static void VerifyMigrationTargets(Assembly modAssembly, Assembly gameAssembly)
    {
        Type migrationType = modAssembly.GetType(
            "DSPVegetationScale.ExistingVegetationMigration",
            throwOnError: true);
        MethodInfo apply = migrationType.GetMethod(
            "Apply",
            BindingFlags.Static | BindingFlags.NonPublic);
        Type factoryType = gameAssembly.GetType("PlanetFactory", throwOnError: true);
        MethodInfo initialize = factoryType.GetMethod(
            "Init",
            BindingFlags.Instance | BindingFlags.Public,
            null,
            new[] { typeof(GameData), typeof(PlanetData), typeof(int) },
            null);
        MethodInfo import = factoryType.GetMethod(
            "Import",
            BindingFlags.Instance | BindingFlags.Public,
            null,
            new[] { typeof(int), typeof(GameData), typeof(Stream), typeof(BinaryReader) },
            null);
        if (apply == null || initialize == null || import == null)
        {
            throw new InvalidOperationException("Existing-save vegetation migration targets changed.");
        }
    }

    private static void VerifyColliderPatches(Assembly modAssembly)
    {
        Type patchType = modAssembly.GetType(
            "DSPVegetationScale.VegetationColliderPatches",
            throwOnError: true);
        patchType.GetMethod("Apply", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { new Harmony(ColliderHarmonyId) });

        MethodInfo addCollider = typeof(PlanetPhysics).GetMethod(
            "AddColliderData",
            BindingFlags.Instance | BindingFlags.Public,
            null,
            new[] { typeof(ColliderData) },
            null);
        Patches addColliderPatches = Harmony.GetPatchInfo(addCollider);
        if (addColliderPatches == null
            || !addColliderPatches.Prefixes.Any(patch => patch.owner == ColliderHarmonyId))
        {
            throw new InvalidOperationException("Scale-aware PlanetPhysics collider patches were not applied.");
        }

        Type geometryType = modAssembly.GetType(
            "DSPVegetationScale.VegetationColliderGeometry",
            throwOnError: true);
        MethodInfo correctRadius = geometryType.GetMethod(
            "CorrectScaledRadius",
            BindingFlags.Static | BindingFlags.NonPublic);
        MethodInfo limitPhysics = geometryType.GetMethod(
            "LimitPhysicsColliderScale",
            BindingFlags.Static | BindingFlags.NonPublic);

        ColliderData sphere = new ColliderData
        {
            idType = (int)EColliderShape.Sphere << 24,
            radius = 2f,
            q = Quaternion.identity
        };
        ColliderData scaledSphere = sphere.BindToObject(
            1,
            0,
            EObjectType.Vegetable,
            Vector3.up,
            Quaternion.identity,
            new Vector3(3f, 4f, 5f));
        object[] sphereCorrection = { scaledSphere, new Vector3(3f, 4f, 5f), scaledSphere };
        correctRadius.Invoke(null, sphereCorrection);
        scaledSphere = (ColliderData)sphereCorrection[2];
        AssertNear(10f, scaledSphere.radius, "scaled sphere radius");
        object[] limitedSphereArgs =
        {
            sphere.BindToObject(1, 0, EObjectType.Vegetable, Vector3.up, Quaternion.identity, new Vector3(3f, 4f, 5f)),
            new Vector3(3f, 4f, 5f),
            1.5f,
            sphere.BindToObject(1, 0, EObjectType.Vegetable, Vector3.up, Quaternion.identity, new Vector3(3f, 4f, 5f))
        };
        limitPhysics.Invoke(null, limitedSphereArgs);
        ColliderData limitedSphere = (ColliderData)limitedSphereArgs[3];
        AssertNear(3f, limitedSphere.radius, "limited player sphere radius");

        ColliderData capsule = new ColliderData
        {
            idType = (int)EColliderShape.Capsule << 24,
            ext = Vector3.up,
            radius = 1f,
            q = Quaternion.identity
        };
        ColliderData scaledCapsule = capsule.BindToObject(
            2,
            0,
            EObjectType.Vegetable,
            Vector3.up,
            Quaternion.identity,
            new Vector3(3f, 6f, 4f));
        object[] capsuleCorrection = { scaledCapsule, new Vector3(3f, 6f, 4f), scaledCapsule };
        correctRadius.Invoke(null, capsuleCorrection);
        scaledCapsule = (ColliderData)capsuleCorrection[2];
        AssertNear(6f, scaledCapsule.radius, "scaled capsule radius");
        ColliderData boundCapsule = capsule.BindToObject(
            2,
            0,
            EObjectType.Vegetable,
            Vector3.up,
            Quaternion.identity,
            new Vector3(3f, 6f, 4f));
        object[] limitedCapsuleArgs =
        {
            boundCapsule,
            new Vector3(3f, 6f, 4f),
            1.5f,
            boundCapsule
        };
        limitPhysics.Invoke(null, limitedCapsuleArgs);
        ColliderData limitedCapsule = (ColliderData)limitedCapsuleArgs[3];
        AssertNear(1.5f, limitedCapsule.radius, "limited player capsule radius");
        AssertNear(1.5f, limitedCapsule.ext.magnitude, "limited player capsule axis");

        ColliderData box = new ColliderData
        {
            idType = (int)EColliderShape.Box << 24,
            ext = Vector3.one,
            q = Quaternion.identity
        };
        ColliderData boundBox = box.BindToObject(
            3,
            0,
            EObjectType.Vegetable,
            Vector3.up,
            Quaternion.identity,
            new Vector3(3f, 4f, 5f));
        object[] limitedBoxArgs =
        {
            boundBox,
            new Vector3(3f, 4f, 5f),
            1.5f,
            boundBox
        };
        limitPhysics.Invoke(null, limitedBoxArgs);
        AssertVectorNear(
            new Vector3(1.5f, 1.5f, 1.5f),
            ((ColliderData)limitedBoxArgs[3]).ext,
            "limited player box");
    }

    private static void VerifyPreservationPatches(Assembly modAssembly, Assembly gameAssembly)
    {
        Type collisionType = Type.GetType(
            "UnityEngine.Collision, UnityEngine.PhysicsModule",
            throwOnError: true);
        MethodInfo collisionHandler = gameAssembly.GetType("PlayerController", throwOnError: true)
            .GetMethod(
                "HandleCollision",
                BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                new[] { collisionType, typeof(bool) },
                null);
        if (collisionHandler == null || collisionHandler.ReturnType != typeof(void))
        {
            throw new InvalidOperationException("Player vegetation collision handler signature changed.");
        }

        MethodInfo damageMethod = gameAssembly.GetType("SkillSystem", throwOnError: true)
            .GetMethod(
                "DamageGroundObjectByLocalCaster",
                BindingFlags.Instance | BindingFlags.Public,
                null,
                new[]
                {
                    typeof(PlanetFactory), typeof(int), typeof(int),
                    typeof(SkillTargetLocal).MakeByRefType(),
                    typeof(SkillTargetLocal).MakeByRefType()
                },
                null);
        Type preservationType = modAssembly.GetType(
            "DSPVegetationScale.EmbeddedPreservationPatches",
            throwOnError: true);
        MethodInfo reduceDamage = preservationType.GetMethod(
            "ReducePlayerCollisionDamage",
            BindingFlags.Static | BindingFlags.NonPublic);
        FieldInfo reducingDamage = preservationType.GetField(
            "reducingPlayerCollisionDamage",
            BindingFlags.Static | BindingFlags.NonPublic);
        if (damageMethod == null || reduceDamage == null || reducingDamage == null)
        {
            throw new InvalidOperationException("Player vegetation damage scaling targets changed.");
        }
        reducingDamage.SetValue(null, true);
        object[] damageArguments = { 100 };
        reduceDamage.Invoke(null, damageArguments);
        reducingDamage.SetValue(null, false);
        if ((int)damageArguments[0] != 10)
        {
            throw new InvalidOperationException(
                $"Player collision damage multiplier mismatch: expected 10, actual {damageArguments[0]}.");
        }

        Type patchType = modAssembly.GetType(
            "DSPVegetationScale.EmbeddedBuildingVegetationPatch",
            throwOnError: true);
        MethodInfo buildFinally = gameAssembly.GetType("PlanetFactory", throwOnError: true)
            .GetMethod("BuildFinally", BindingFlags.Instance | BindingFlags.Public);
        MethodInfo flattenTerrain = gameAssembly.GetType("PlanetFactory", throwOnError: true)
            .GetMethod(
                "FlattenTerrain",
                BindingFlags.Instance | BindingFlags.Public,
                null,
                new[]
                {
                    typeof(Vector3), typeof(Quaternion), typeof(Bounds), typeof(float), typeof(float),
                    typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(Bounds)
                },
                null);
        MethodInfo apply = patchType.GetMethod("Apply", BindingFlags.Static | BindingFlags.NonPublic);
        if (buildFinally == null || flattenTerrain == null || apply == null)
        {
            throw new InvalidOperationException("Embedded building preservation targets changed.");
        }
    }

    private static void AssertNear(float expected, float actual, string name)
    {
        if (Math.Abs(expected - actual) > 0.0001f)
        {
            throw new InvalidOperationException(
                $"{name}: expected {expected}, actual {actual}.");
        }
    }

    private static void AssertVectorNear(Vector3 expected, Vector3 actual, string name)
    {
        AssertNear(expected.x, actual.x, name + " x");
        AssertNear(expected.y, actual.y, name + " y");
        AssertNear(expected.z, actual.z, name + " z");
    }

    private static void VerifyLegacyConfigMigration(Assembly modAssembly)
    {
        string configPath = Path.Combine(
            Path.GetTempPath(),
            "DSPVegetationScale-migration-" + Guid.NewGuid().ToString("N") + ".cfg");
        try
        {
            File.WriteAllText(
                configPath,
                "[1 - Super-large / 超大型]\r\n" +
                "Peak multiplier minimum / 波峰倍数下限 = 10\r\n" +
                "Peak multiplier maximum / 波峰倍数上限 = 15\r\n\r\n" +
                "[2 - Large / 大型]\r\n" +
                "Peak multiplier minimum / 波峰倍数下限 = 5\r\n" +
                "Peak multiplier maximum / 波峰倍数上限 = 8\r\n\r\n" +
                "[3 - Triple peak / 三峰型]\r\n" +
                "Small peak minimum / 小型峰下限 = 3\r\n" +
                "Small peak maximum / 小型峰上限 = 6\r\n" +
                "Medium peak minimum / 中型峰下限 = 10\r\n" +
                "Medium peak maximum / 中型峰上限 = 15\r\n" +
                "Large peak minimum / 大型峰下限 = 20\r\n" +
                "Large peak maximum / 大型峰上限 = 25\r\n\r\n" +
                "[4 - Giant vegetation / 巨型植被]\r\n" +
                "Minimum multiplier / 最小倍数 = 5\r\n" +
                "Maximum multiplier / 最大倍数 = 7\r\n");

            ConfigFile config = new ConfigFile(configPath, false);
            Type configType = modAssembly.GetType("DSPVegetationScale.ModConfig", throwOnError: true);
            configType.GetMethod("Bind", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { config });

            VerifyConfigValue(config, "1 - Super-large / 超大型", "Peak multiplier minimum / 波峰倍数下限", 3.5f);
            VerifyConfigValue(config, "1 - Super-large / 超大型", "Peak multiplier maximum / 波峰倍数上限", 5f);
            VerifyConfigValue(config, "2 - Large / 大型", "Peak multiplier minimum / 波峰倍数下限", 2.5f);
            VerifyConfigValue(config, "2 - Large / 大型", "Peak multiplier maximum / 波峰倍数上限", 3.5f);
            VerifyConfigValue(config, "3 - Triple peak / 三峰型", "Small peak minimum / 小型峰下限", 1f);
            VerifyConfigValue(config, "3 - Triple peak / 三峰型", "Small peak maximum / 小型峰上限", 1.5f);
            VerifyConfigValue(config, "3 - Triple peak / 三峰型", "Medium peak minimum / 中型峰下限", 2.5f);
            VerifyConfigValue(config, "3 - Triple peak / 三峰型", "Medium peak maximum / 中型峰上限", 3.5f);
            VerifyConfigValue(config, "3 - Triple peak / 三峰型", "Large peak minimum / 大型峰下限", 4.75f);
            VerifyConfigValue(config, "3 - Triple peak / 三峰型", "Large peak maximum / 大型峰上限", 6f);
            VerifyConfigValue(config, "4 - Giant vegetation / 巨型植被", "Minimum multiplier / 最小倍数", 8f);
            VerifyConfigValue(config, "4 - Giant vegetation / 巨型植被", "Maximum multiplier / 最大倍数", 15f);

            if (!config.TryGetEntry(
                    "0 - General / 常规",
                    "Config schema version / 配置版本",
                    out ConfigEntry<int> version)
                || version.Value != 2)
            {
                throw new InvalidOperationException("Legacy config schema version was not migrated to 2.");
            }
        }
        finally
        {
            if (File.Exists(configPath))
            {
                File.Delete(configPath);
            }
        }
    }

    private static void VerifyConfigValue(
        ConfigFile config,
        string section,
        string key,
        float expected)
    {
        if (!config.TryGetEntry(section, key, out ConfigEntry<float> entry)
            || Math.Abs(entry.Value - expected) > 0.0001f)
        {
            throw new InvalidOperationException(
                $"Migrated config mismatch for [{section}] {key}: expected {expected}, actual {entry?.Value}.");
        }
    }

    private static Type[] GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            return exception.Types.Where(type => type != null).ToArray();
        }
    }

    private static Assembly ResolveAssembly(object sender, ResolveEventArgs args)
    {
        string fileName = new AssemblyName(args.Name).Name + ".dll";
        string[] directories =
        {
            AppDomain.CurrentDomain.BaseDirectory,
            bepInExCoreDirectory,
            gameManagedDirectory
        };

        foreach (string directory in directories)
        {
            string candidate = Path.Combine(directory, fileName);
            if (File.Exists(candidate))
            {
                return Assembly.LoadFrom(candidate);
            }
        }

        return null;
    }
}
