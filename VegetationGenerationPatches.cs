using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace DSPVegetationScale
{
    internal static class VegetationGenerationPatches
    {
        [ThreadStatic]
        private static GenerationContext currentContext;

        private static DistributionSettings settings;
        internal static int Apply(
            Harmony harmony,
            DistributionSettings distributionSettings)
        {
            if (harmony == null)
            {
                throw new ArgumentNullException(nameof(harmony));
            }

            settings = distributionSettings ?? throw new ArgumentNullException(nameof(distributionSettings));
            MethodInfo addVegetation = AccessTools.Method(
                typeof(PlanetRawData),
                nameof(PlanetRawData.AddVegeData),
                new[] { typeof(VegeData) });
            if (addVegetation == null || addVegetation.ReturnType != typeof(int))
            {
                throw new MissingMethodException("PlanetRawData.AddVegeData(VegeData) has changed.");
            }

            HarmonyMethod addVegetationPrefix = new HarmonyMethod(
                typeof(VegetationGenerationPatches),
                nameof(AddVegetationPrefix))
            {
                priority = Priority.Last
            };
            harmony.Patch(addVegetation, prefix: addVegetationPrefix);

            MethodInfo enter = AccessTools.Method(
                typeof(VegetationGenerationPatches),
                nameof(EnterGeneration));
            MethodInfo exit = AccessTools.Method(
                typeof(VegetationGenerationPatches),
                nameof(ExitGeneration));
            List<MethodInfo> generationMethods = FindGenerationMethods().ToList();
            if (generationMethods.Count == 0)
            {
                throw new MissingMethodException("No PlanetAlgorithm.GenerateVegetables implementation was found.");
            }

            foreach (MethodInfo method in generationMethods)
            {
                HarmonyMethod generationPrefix = new HarmonyMethod(enter)
                {
                    priority = Priority.First
                };
                HarmonyMethod generationFinalizer = new HarmonyMethod(exit)
                {
                    priority = Priority.Last
                };
                harmony.Patch(
                    method,
                    prefix: generationPrefix,
                    finalizer: generationFinalizer);
            }

            return generationMethods.Count;
        }

        private static IEnumerable<MethodInfo> FindGenerationMethods()
        {
            HashSet<MethodInfo> methods = new HashSet<MethodInfo>();
            Assembly gameAssembly = typeof(PlanetAlgorithm).Assembly;
            for (int algorithmId = 0; algorithmId <= 14; algorithmId++)
            {
                Type type = gameAssembly.GetType(
                    "PlanetAlgorithm" + algorithmId,
                    throwOnError: false);
                AddGenerationMethod(type, methods);
            }

            // Galactic Scale can run a custom vegetation delegate without entering a vanilla algorithm.
            // Resolve only its exact public type; never enumerate unrelated mod types.
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                string assemblyName;
                try
                {
                    assemblyName = assembly.GetName().Name;
                }
                catch
                {
                    continue;
                }

                if (string.Equals(assemblyName, "GalacticScale", StringComparison.OrdinalIgnoreCase))
                {
                    AddGenerationMethod(
                        assembly.GetType("GalacticScale.GS2PlanetAlgorithm", throwOnError: false),
                        methods);
                    break;
                }
            }

            return methods.OrderBy(method => method.DeclaringType?.FullName, StringComparer.Ordinal);
        }

        private static void AddGenerationMethod(Type type, ISet<MethodInfo> methods)
        {
            if (type == null || !typeof(PlanetAlgorithm).IsAssignableFrom(type))
            {
                return;
            }

            MethodInfo method = type.GetMethod(
                nameof(PlanetAlgorithm.GenerateVegetables),
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
                null,
                Type.EmptyTypes,
                null);
            if (method != null && !method.IsAbstract && method.ReturnType == typeof(void))
            {
                methods.Add(method);
            }
        }

        private static void EnterGeneration(PlanetData ___planet, out GenerationContext __state)
        {
            __state = currentContext;
            currentContext = ___planet == null
                ? default(GenerationContext)
                : new GenerationContext(
                    ___planet,
                    VegetationDistribution.CreateProfile(___planet.seed, ___planet.id, settings));
        }

        private static Exception ExitGeneration(Exception __exception, GenerationContext __state)
        {
            GenerationContext completedContext = currentContext;
            try
            {
                bool nestedSamePlanet = __state.Planet != null
                    && ReferenceEquals(__state.Planet, completedContext.Planet);
                if (__exception == null
                    && completedContext.Planet?.data != null
                    && !nestedSamePlanet)
                {
                    GiantVegetationApplicator.Apply(
                        completedContext.Planet,
                        completedContext.Planet.data.vegePool,
                        completedContext.Planet.data.vegeCursor,
                        settings);
                }
            }
            finally
            {
                currentContext = __state;
            }

            return __exception;
        }

        private static void AddVegetationPrefix(
            PlanetRawData __instance,
            [HarmonyArgument(0)] ref VegeData vegetation)
        {
            PlanetData planet = currentContext.Planet;
            if (planet == null || planet.data != __instance || settings == null)
            {
                return;
            }

            uint plantKey = VegetationDistribution.CreatePlantKey(
                planet.seed,
                planet.id,
                __instance.vegeCursor,
                vegetation.protoId,
                vegetation.pos.x,
                vegetation.pos.y,
                vegetation.pos.z);
            float multiplier = VegetationDistribution.SampleMultiplier(currentContext.Profile, plantKey);
            vegetation.scl *= multiplier;
        }

        private struct GenerationContext
        {
            internal GenerationContext(PlanetData planet, PlanetVegetationProfile profile)
            {
                Planet = planet;
                Profile = profile;
            }

            internal PlanetData Planet { get; }

            internal PlanetVegetationProfile Profile { get; }
        }
    }
}
