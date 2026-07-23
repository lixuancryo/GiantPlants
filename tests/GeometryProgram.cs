using System;
using UnityEngine;

namespace DSPPreserveVegetation
{
    internal static class Program
    {
        private static int assertions;

        private static int Main()
        {
            try
            {
                SphereTests();
                SphereBoxCornerTests();
                CapsuleBoxTests();
                CapsuleCapsuleTests();
                OrientedBoxTests();
                Console.WriteLine($"Geometry tests passed: {assertions}");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception);
                return 1;
            }
        }

        private static void SphereTests()
        {
            ColliderData first = Sphere(Vector3.zero, 1f);
            AssertTrue(ColliderIntersection.Overlaps(first, Sphere(new Vector3(1.5f, 0f, 0f), 1f)), "overlapping spheres");
            AssertFalse(ColliderIntersection.Overlaps(first, Sphere(new Vector3(2f, 0f, 0f), 1f)), "touching spheres");
            AssertFalse(ColliderIntersection.Overlaps(first, Sphere(new Vector3(2.1f, 0f, 0f), 1f)), "separate spheres");
        }

        private static void SphereBoxCornerTests()
        {
            ColliderData box = Box(Vector3.zero, Vector3.one, Quaternion.identity);
            AssertFalse(
                ColliderIntersection.Overlaps(Sphere(new Vector3(1.9f, 1.9f, 0f), 1f), box),
                "sphere outside a box corner");
            AssertTrue(
                ColliderIntersection.Overlaps(Sphere(new Vector3(1.5f, 1.5f, 0f), 1f), box),
                "sphere penetrating a box corner");
            ColliderData rotated = Box(Vector3.zero, new Vector3(2f, 1f, 0.5f), Yaw(45f));
            AssertTrue(
                ColliderIntersection.Overlaps(Sphere(new Vector3(1.2f, 0f, -1.2f), 0.5f), rotated),
                "sphere penetrating a rotated box");
            AssertFalse(
                ColliderIntersection.Overlaps(Sphere(new Vector3(2.2f, 0f, -2.2f), 0.5f), rotated),
                "sphere separate from a rotated box");
        }

        private static void CapsuleBoxTests()
        {
            ColliderData box = Box(Vector3.zero, Vector3.one, Quaternion.identity);
            ColliderData parallel = Capsule(new Vector3(0f, 1.5f, 0f), new Vector3(2f, 0f, 0f), 0.4f);
            AssertFalse(ColliderIntersection.Overlaps(parallel, box), "parallel capsule outside a box face");
            parallel.radius = 0.6f;
            AssertTrue(ColliderIntersection.Overlaps(parallel, box), "parallel capsule penetrating a box face");
        }

        private static void CapsuleCapsuleTests()
        {
            ColliderData first = Capsule(Vector3.zero, new Vector3(2f, 0f, 0f), 0.3f);
            ColliderData near = Capsule(new Vector3(0f, 0.5f, 0f), new Vector3(2f, 0f, 0f), 0.3f);
            ColliderData far = Capsule(new Vector3(0f, 0.7f, 0f), new Vector3(2f, 0f, 0f), 0.3f);
            AssertTrue(ColliderIntersection.Overlaps(first, near), "overlapping parallel capsules");
            AssertFalse(ColliderIntersection.Overlaps(first, far), "separate parallel capsules");
            ColliderData crossing = Capsule(Vector3.zero, new Vector3(0f, 2f, 0f), 0.1f);
            AssertTrue(ColliderIntersection.Overlaps(first, crossing), "crossing capsules");
        }

        private static void OrientedBoxTests()
        {
            ColliderData first = Box(Vector3.zero, Vector3.one, Quaternion.identity);
            ColliderData rotated = Box(
                new Vector3(1.5f, 0f, 0f),
                Vector3.one,
                Yaw(45f));
            AssertTrue(ColliderIntersection.Overlaps(first, rotated), "overlapping rotated boxes");
            rotated.pos = new Vector3(3f, 0f, 0f);
            AssertFalse(ColliderIntersection.Overlaps(first, rotated), "separate rotated boxes");
            AssertFalse(
                ColliderIntersection.Overlaps(first, Box(new Vector3(2f, 0f, 0f), Vector3.one, Quaternion.identity)),
                "touching boxes");
        }

        private static ColliderData Sphere(Vector3 position, float radius)
        {
            return new ColliderData
            {
                idType = (int)EColliderShape.Sphere << 24,
                pos = position,
                radius = radius,
                q = Quaternion.identity
            };
        }

        private static ColliderData Capsule(Vector3 position, Vector3 halfSegment, float radius)
        {
            return new ColliderData
            {
                idType = (int)EColliderShape.Capsule << 24,
                pos = position,
                ext = halfSegment,
                radius = radius,
                q = Quaternion.identity
            };
        }

        private static ColliderData Box(Vector3 position, Vector3 extents, Quaternion rotation)
        {
            return new ColliderData
            {
                idType = (int)EColliderShape.Box << 24,
                pos = position,
                ext = extents,
                q = rotation
            };
        }

        private static Quaternion Yaw(float degrees)
        {
            double halfRadians = degrees * Math.PI / 360.0;
            return new Quaternion(0f, (float)Math.Sin(halfRadians), 0f, (float)Math.Cos(halfRadians));
        }

        private static void AssertTrue(bool value, string name)
        {
            assertions++;
            if (!value)
            {
                throw new InvalidOperationException($"Expected true: {name}");
            }
        }

        private static void AssertFalse(bool value, string name)
        {
            assertions++;
            if (value)
            {
                throw new InvalidOperationException($"Expected false: {name}");
            }
        }
    }
}

