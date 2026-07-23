using System;
using UnityEngine;

namespace DSPVegetationScale
{
    internal static class VegetationColliderGeometry
    {
        internal static void CorrectScaledRadius(
            ColliderData source,
            Vector3 scale,
            ref ColliderData bound)
        {
            Vector3 absoluteScale = Absolute(scale);
            if (source.shape == EColliderShape.Sphere
                || source.shape == EColliderShape.Capsule)
            {
                bound.radius = source.radius * Mathf.Max(
                    absoluteScale.x,
                    Mathf.Max(absoluteScale.y, absoluteScale.z));
            }
        }

        internal static void LimitPhysicsColliderScale(
            ColliderData boundBeforeCorrection,
            Vector3 actualScale,
            float maximumScale,
            ref ColliderData collider)
        {
            Vector3 absoluteScale = Absolute(actualScale);
            maximumScale = Mathf.Max(1f, maximumScale);
            if (collider.shape == EColliderShape.Box)
            {
                collider.ext = new Vector3(
                    LimitBoundExtent(collider.ext.x, absoluteScale.x, maximumScale),
                    LimitBoundExtent(collider.ext.y, absoluteScale.y, maximumScale),
                    LimitBoundExtent(collider.ext.z, absoluteScale.z, maximumScale));
                return;
            }

            float actualMaximum = Mathf.Max(
                absoluteScale.x,
                Mathf.Max(absoluteScale.y, absoluteScale.z));
            float limitedMaximum = Mathf.Min(actualMaximum, maximumScale);
            if (collider.shape == EColliderShape.Capsule && actualMaximum > 1E-6f)
            {
                collider.ext *= limitedMaximum / actualMaximum;
            }

            if (collider.shape == EColliderShape.Sphere
                || collider.shape == EColliderShape.Capsule)
            {
                collider.radius = boundBeforeCorrection.radius * limitedMaximum;
            }
        }

        private static float LimitBoundExtent(float boundExtent, float actualScale, float maximumScale)
        {
            return actualScale > maximumScale && actualScale > 1E-6f
                ? boundExtent * maximumScale / actualScale
                : boundExtent;
        }

        private static Vector3 Absolute(Vector3 value)
        {
            return new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
        }
    }
}
