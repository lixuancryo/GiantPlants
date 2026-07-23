using System;
using UnityEngine;

namespace DSPPreserveVegetation
{
    internal static class ColliderIntersection
    {
        private const float RequiredPenetration = 0.001f;

        internal static bool Overlaps(ColliderData first, ColliderData second)
        {
            if (first.idType == 0 || second.idType == 0)
            {
                return false;
            }

            switch (first.shape)
            {
                case EColliderShape.Sphere:
                    return SphereOverlaps(first, second);
                case EColliderShape.Capsule:
                    return CapsuleOverlaps(first, second);
                case EColliderShape.Box:
                    return BoxOverlaps(first, second);
                default:
                    return false;
            }
        }

        private static bool SphereOverlaps(ColliderData sphere, ColliderData other)
        {
            switch (other.shape)
            {
                case EColliderShape.Sphere:
                    return IsWithinRadius(
                        (sphere.pos - other.pos).sqrMagnitude,
                        sphere.radius + other.radius);
                case EColliderShape.Capsule:
                    GetCapsuleSegment(other, out Vector3 start, out Vector3 end);
                    return IsWithinRadius(
                        PointSegmentDistanceSquared(sphere.pos, start, end),
                        sphere.radius + other.radius);
                case EColliderShape.Box:
                    return IsWithinRadius(
                        PointBoxDistanceSquared(sphere.pos, other),
                        sphere.radius);
                default:
                    return false;
            }
        }

        private static bool CapsuleOverlaps(ColliderData capsule, ColliderData other)
        {
            GetCapsuleSegment(capsule, out Vector3 start, out Vector3 end);

            switch (other.shape)
            {
                case EColliderShape.Sphere:
                    return IsWithinRadius(
                        PointSegmentDistanceSquared(other.pos, start, end),
                        capsule.radius + other.radius);
                case EColliderShape.Capsule:
                    GetCapsuleSegment(other, out Vector3 otherStart, out Vector3 otherEnd);
                    return IsWithinRadius(
                        SegmentSegmentDistanceSquared(start, end, otherStart, otherEnd),
                        capsule.radius + other.radius);
                case EColliderShape.Box:
                    return IsWithinRadius(
                        SegmentBoxDistanceSquared(start, end, other),
                        capsule.radius);
                default:
                    return false;
            }
        }

        private static bool BoxOverlaps(ColliderData box, ColliderData other)
        {
            switch (other.shape)
            {
                case EColliderShape.Sphere:
                    return IsWithinRadius(
                        PointBoxDistanceSquared(other.pos, box),
                        other.radius);
                case EColliderShape.Capsule:
                    GetCapsuleSegment(other, out Vector3 start, out Vector3 end);
                    return IsWithinRadius(
                        SegmentBoxDistanceSquared(start, end, box),
                        other.radius);
                case EColliderShape.Box:
                    return BoxesOverlap(box, other);
                default:
                    return false;
            }
        }

        private static bool IsWithinRadius(float distanceSquared, float combinedRadius)
        {
            float radius = combinedRadius - RequiredPenetration;
            return radius > 0f && distanceSquared < radius * radius;
        }

        private static void GetCapsuleSegment(ColliderData capsule, out Vector3 start, out Vector3 end)
        {
            Vector3 halfSegment = capsule.q * capsule.ext;
            start = capsule.pos - halfSegment;
            end = capsule.pos + halfSegment;
        }

        private static float PointSegmentDistanceSquared(Vector3 point, Vector3 start, Vector3 end)
        {
            Vector3 segment = end - start;
            float lengthSquared = segment.sqrMagnitude;
            if (lengthSquared <= 1E-12f)
            {
                return (point - start).sqrMagnitude;
            }

            float amount = Mathf.Clamp01(Vector3.Dot(point - start, segment) / lengthSquared);
            return (point - (start + segment * amount)).sqrMagnitude;
        }

        private static float PointBoxDistanceSquared(Vector3 point, ColliderData box)
        {
            Quaternion inverse = Inverse(box.q);
            Vector3 localPoint = inverse * (point - box.pos);
            return PointAabbDistanceSquared(localPoint, Absolute(box.ext));
        }

        private static float SegmentBoxDistanceSquared(Vector3 start, Vector3 end, ColliderData box)
        {
            Quaternion inverse = Inverse(box.q);
            Vector3 localStart = inverse * (start - box.pos);
            Vector3 localEnd = inverse * (end - box.pos);
            return SegmentAabbDistanceSquared(localStart, localEnd, Absolute(box.ext));
        }

        private static float PointAabbDistanceSquared(Vector3 point, Vector3 extents)
        {
            float dx = Mathf.Max(Mathf.Abs(point.x) - extents.x, 0f);
            float dy = Mathf.Max(Mathf.Abs(point.y) - extents.y, 0f);
            float dz = Mathf.Max(Mathf.Abs(point.z) - extents.z, 0f);
            return dx * dx + dy * dy + dz * dz;
        }

        private static float SegmentAabbDistanceSquared(Vector3 start, Vector3 end, Vector3 extents)
        {
            Vector3 direction = end - start;
            float[] breakpoints = new float[8];
            int count = 0;
            breakpoints[count++] = 0f;
            breakpoints[count++] = 1f;
            AddBreakpoints(start.x, direction.x, extents.x, breakpoints, ref count);
            AddBreakpoints(start.y, direction.y, extents.y, breakpoints, ref count);
            AddBreakpoints(start.z, direction.z, extents.z, breakpoints, ref count);
            Array.Sort(breakpoints, 0, count);

            float minimum = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                minimum = Mathf.Min(minimum, EvaluateSegmentPoint(start, direction, breakpoints[i], extents));
                if (i == count - 1 || breakpoints[i + 1] - breakpoints[i] <= 1E-7f)
                {
                    continue;
                }

                float lower = breakpoints[i];
                float upper = breakpoints[i + 1];
                float midpoint = (lower + upper) * 0.5f;
                float quadratic = 0f;
                float linear = 0f;
                AccumulateDistanceTerm(start.x, direction.x, extents.x, midpoint, ref quadratic, ref linear);
                AccumulateDistanceTerm(start.y, direction.y, extents.y, midpoint, ref quadratic, ref linear);
                AccumulateDistanceTerm(start.z, direction.z, extents.z, midpoint, ref quadratic, ref linear);

                if (quadratic > 1E-12f)
                {
                    float closest = Mathf.Clamp(-linear / (2f * quadratic), lower, upper);
                    minimum = Mathf.Min(minimum, EvaluateSegmentPoint(start, direction, closest, extents));
                }
            }

            return minimum;
        }

        private static void AddBreakpoints(
            float start,
            float direction,
            float extent,
            float[] breakpoints,
            ref int count)
        {
            if (Mathf.Abs(direction) <= 1E-12f)
            {
                return;
            }

            AddBreakpoint((-extent - start) / direction, breakpoints, ref count);
            AddBreakpoint((extent - start) / direction, breakpoints, ref count);
        }

        private static void AddBreakpoint(float value, float[] breakpoints, ref int count)
        {
            if (value > 0f && value < 1f)
            {
                breakpoints[count++] = value;
            }
        }

        private static void AccumulateDistanceTerm(
            float start,
            float direction,
            float extent,
            float midpoint,
            ref float quadratic,
            ref float linear)
        {
            float value = start + direction * midpoint;
            float boundary;
            if (value < -extent)
            {
                boundary = -extent;
            }
            else if (value > extent)
            {
                boundary = extent;
            }
            else
            {
                return;
            }

            quadratic += direction * direction;
            linear += 2f * direction * (start - boundary);
        }

        private static float EvaluateSegmentPoint(
            Vector3 start,
            Vector3 direction,
            float amount,
            Vector3 extents)
        {
            return PointAabbDistanceSquared(start + direction * amount, extents);
        }

        private static float SegmentSegmentDistanceSquared(
            Vector3 firstStart,
            Vector3 firstEnd,
            Vector3 secondStart,
            Vector3 secondEnd)
        {
            Vector3 first = firstEnd - firstStart;
            Vector3 second = secondEnd - secondStart;
            Vector3 offset = firstStart - secondStart;
            float firstLength = Vector3.Dot(first, first);
            float cross = Vector3.Dot(first, second);
            float secondLength = Vector3.Dot(second, second);
            float firstOffset = Vector3.Dot(first, offset);
            float secondOffset = Vector3.Dot(second, offset);
            float denominator = firstLength * secondLength - cross * cross;
            float firstNumerator;
            float secondNumerator;
            float firstDenominator = denominator;
            float secondDenominator = denominator;

            if (firstLength <= 1E-12f)
            {
                return PointSegmentDistanceSquared(firstStart, secondStart, secondEnd);
            }
            if (secondLength <= 1E-12f)
            {
                return PointSegmentDistanceSquared(secondStart, firstStart, firstEnd);
            }

            if (denominator < 1E-12f)
            {
                firstNumerator = 0f;
                firstDenominator = 1f;
                secondNumerator = secondOffset;
                secondDenominator = secondLength;
            }
            else
            {
                firstNumerator = cross * secondOffset - secondLength * firstOffset;
                secondNumerator = firstLength * secondOffset - cross * firstOffset;
                if (firstNumerator < 0f)
                {
                    firstNumerator = 0f;
                    secondNumerator = secondOffset;
                    secondDenominator = secondLength;
                }
                else if (firstNumerator > firstDenominator)
                {
                    firstNumerator = firstDenominator;
                    secondNumerator = secondOffset + cross;
                    secondDenominator = secondLength;
                }
            }

            if (secondNumerator < 0f)
            {
                secondNumerator = 0f;
                if (-firstOffset < 0f)
                {
                    firstNumerator = 0f;
                }
                else if (-firstOffset > firstLength)
                {
                    firstNumerator = firstDenominator;
                }
                else
                {
                    firstNumerator = -firstOffset;
                    firstDenominator = firstLength;
                }
            }
            else if (secondNumerator > secondDenominator)
            {
                secondNumerator = secondDenominator;
                if (cross - firstOffset < 0f)
                {
                    firstNumerator = 0f;
                }
                else if (cross - firstOffset > firstLength)
                {
                    firstNumerator = firstDenominator;
                }
                else
                {
                    firstNumerator = cross - firstOffset;
                    firstDenominator = firstLength;
                }
            }

            float firstAmount = Mathf.Abs(firstNumerator) < 1E-12f ? 0f : firstNumerator / firstDenominator;
            float secondAmount = Mathf.Abs(secondNumerator) < 1E-12f ? 0f : secondNumerator / secondDenominator;
            Vector3 separation = offset + first * firstAmount - second * secondAmount;
            return separation.sqrMagnitude;
        }

        private static bool BoxesOverlap(ColliderData first, ColliderData second)
        {
            Vector3[] firstAxes = GetBoxAxes(first.q);
            Vector3[] secondAxes = GetBoxAxes(second.q);
            Vector3[] testAxes = new Vector3[15];
            int cursor = 0;
            for (int i = 0; i < 3; i++)
            {
                testAxes[cursor++] = firstAxes[i];
                testAxes[cursor++] = secondAxes[i];
            }
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    testAxes[cursor++] = Vector3.Cross(firstAxes[i], secondAxes[j]);
                }
            }

            Vector3 firstExtents = Absolute(first.ext);
            Vector3 secondExtents = Absolute(second.ext);
            Vector3 offset = second.pos - first.pos;
            for (int i = 0; i < cursor; i++)
            {
                Vector3 axis = testAxes[i];
                float axisLengthSquared = axis.sqrMagnitude;
                if (axisLengthSquared <= 1E-10f)
                {
                    continue;
                }

                axis /= Mathf.Sqrt(axisLengthSquared);
                float firstRadius = ProjectBox(firstAxes, firstExtents, axis);
                float secondRadius = ProjectBox(secondAxes, secondExtents, axis);
                if (Mathf.Abs(Vector3.Dot(offset, axis)) >= firstRadius + secondRadius - RequiredPenetration)
                {
                    return false;
                }
            }

            return true;
        }

        private static Vector3[] GetBoxAxes(Quaternion rotation)
        {
            return new[]
            {
                (rotation * Vector3.right).normalized,
                (rotation * Vector3.up).normalized,
                (rotation * Vector3.forward).normalized
            };
        }

        private static float ProjectBox(Vector3[] axes, Vector3 extents, Vector3 testAxis)
        {
            return extents.x * Mathf.Abs(Vector3.Dot(axes[0], testAxis))
                + extents.y * Mathf.Abs(Vector3.Dot(axes[1], testAxis))
                + extents.z * Mathf.Abs(Vector3.Dot(axes[2], testAxis));
        }

        private static Vector3 Absolute(Vector3 value)
        {
            return new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
        }

        private static Quaternion Inverse(Quaternion rotation)
        {
            float norm = rotation.x * rotation.x
                + rotation.y * rotation.y
                + rotation.z * rotation.z
                + rotation.w * rotation.w;
            if (norm <= 1E-12f)
            {
                return Quaternion.identity;
            }

            float reciprocal = 1f / norm;
            return new Quaternion(
                -rotation.x * reciprocal,
                -rotation.y * reciprocal,
                -rotation.z * reciprocal,
                rotation.w * reciprocal);
        }
    }
}

