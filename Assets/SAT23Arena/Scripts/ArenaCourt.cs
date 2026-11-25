using UnityEngine;

namespace SAT23.Arena
{
    // Distances are in the same screen-independent units as the reference court.
    internal sealed class ArenaCourt
    {
        public const float Radius = 270f;
        public const float WallHalfWidth = 6f;
        public const float ChainLength = Radius * 1.35f;
        private static readonly float[] Spans = { 0.92f, 0.80f, 0.70f, 0.62f };
        private readonly Vector2[] ends = new Vector2[8];
        private readonly Vector2[] gapEntrances = new Vector2[4];
        private readonly Vector2[] outerRoute = new Vector2[16];
        private float offset;
        private float halfSpan;

        public void SetRound(int round)
        {
            offset = -0.35f * (round - 1);
            halfSpan = Spans[round - 1] * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                float angle = offset + i * Mathf.PI * 0.5f;
                ends[2 * i] = Direction(angle - halfSpan) * Radius;
                ends[2 * i + 1] = Direction(angle + halfSpan) * Radius;
                gapEntrances[i] = Direction(angle + Mathf.PI * 0.25f) * (Radius - 46f);
            }
            for (int i = 0; i < outerRoute.Length; i++)
            {
                outerRoute[i] = Direction(offset + i * Mathf.PI / 8f) * (Radius + 45f);
            }
        }

        public static Vector2 Direction(float radians)
        {
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }

        public bool HasBumper(Vector2 radial)
        {
            float quarter = Mathf.PI * 0.5f;
            float a = Mathf.Atan2(radial.y, radial.x) - offset;
            return Mathf.Abs(Mathf.Repeat(a + quarter * 0.5f, quarter) - quarter * 0.5f) <= halfSpan;
        }

        // First entry into a disk, with a unit travel direction. Includes initial overlap.
        public static float DiskEntry(Vector2 start, Vector2 dir, Vector2 center, float radius)
        {
            Vector2 from = start - center;
            float c = from.sqrMagnitude - radius * radius;
            if (c <= 0f) return 0f;
            float b = Vector2.Dot(from, dir);
            float det = b * b - c;
            return b < 0f && det >= 0f ? -b - Mathf.Sqrt(det) : float.PositiveInfinity;
        }

        public static float DistanceToChainEnd(Vector2 offsetFromOwner, Vector2 dir)
        {
            float radialSpace = ChainLength * ChainLength - offsetFromOwner.sqrMagnitude;
            if (radialSpace <= 0f) return 0f;
            float along = Vector2.Dot(offsetFromOwner, dir);
            return Mathf.Sqrt(along * along + radialSpace) - along;
        }

        // Sweep the whole disk against both faces and the rounded ends of each bumper.
        public bool Cast(Vector2 start, Vector2 dir, float maxDistance, float radius,
                         out float distance, out Vector2 normal)
        {
            distance = maxDistance;
            normal = Vector2.zero;
            if (maxDistance <= 0f) return false;
            float padding = radius + WallHalfWidth;
            float inner = Radius - padding;
            Vector2 end = start + dir * maxDistance;
            if (Mathf.Max(start.sqrMagnitude, end.sqrMagnitude) < inner * inner) return false;

            CheckFace(start, dir, inner, true, ref distance, ref normal);
            CheckFace(start, dir, Radius + padding, false, ref distance, ref normal);
            foreach (Vector2 cap in ends)
            {
                float t = DiskEntry(start, dir, cap, padding);
                if (t > distance) continue;
                Vector2 n = (start + dir * t - cap).normalized;
                if (Vector2.Dot(dir, n) >= -0.0001f) continue;
                distance = t;
                normal = n;
            }
            return normal.sqrMagnitude > 0f;
        }

        private void CheckFace(Vector2 start, Vector2 dir, float surface, bool inner,
                               ref float distance, ref Vector2 normal)
        {
            float b = Vector2.Dot(start, dir);
            float det = b * b + surface * surface - start.sqrMagnitude;
            if (det < 0f) return;
            float t = -b + (inner ? Mathf.Sqrt(det) : -Mathf.Sqrt(det));
            if (t < -0.001f || t > distance) return;
            t = Mathf.Max(0f, t);
            Vector2 radial = (start + dir * t).normalized;
            Vector2 n = inner ? -radial : radial;
            if (Vector2.Dot(dir, n) >= -0.0001f || !HasBumper(radial)) return;
            distance = t;
            normal = n;
        }

        public Vector2 Clip(Vector2 start, Vector2 target, float radius)
        {
            Vector2 delta = target - start;
            float length = delta.magnitude;
            if (length < 0.0001f) return start;
            Vector2 dir = delta / length;
            return Cast(start, dir, length, radius, out float hit, out _)
                ? start + dir * Mathf.Max(0f, hit - 0.02f) : target;
        }

        public bool ClearReturnPath(Vector2 from, Vector2 to)
        {
            Vector2 delta = to - from;
            return !Cast(from, delta.normalized, delta.magnitude, ArenaFighter.BallRadius, out _, out _);
        }

        // A moving owner can end up on the opposite side of a rounded cap.
        // Re-enter via an open gap, using the clear outer rim if the ball bounced outside.
        public Vector2 ReturnWaypoint(Vector2 ball, Vector2 owner)
        {
            if (ClearReturnPath(ball, Vector2.zero)) return Vector2.zero;
            float best = float.PositiveInfinity;
            Vector2 result = ball;
            for (int gap = 0; gap < 4; gap++)
            {
                Vector2 entrance = gapEntrances[gap];
                float cost = (ball - entrance).magnitude + (entrance - owner).magnitude;
                if (cost < best && ClearReturnPath(ball, entrance))
                {
                    best = cost;
                    result = entrance;
                }
            }
            if (best < float.PositiveInfinity) return result;

            float side = (outerRoute[1] - outerRoute[0]).magnitude;
            for (int i = 0; i < outerRoute.Length; i++)
            {
                Vector2 node = outerRoute[i];
                float start = (ball - node).magnitude;
                if (start < 0.5f || !ClearReturnPath(ball, node)) continue;
                for (int gap = 0; gap < 4; gap++)
                {
                    int hops = Mathf.Abs(i - (4 * gap + 2));
                    hops = Mathf.Min(hops, outerRoute.Length - hops);
                    float cost = start + side * hops + (gapEntrances[gap] - owner).magnitude;
                    if (cost >= best) continue;
                    best = cost;
                    result = node;
                }
            }
            return result;
        }

        public bool SafeLanding(Vector2 position)
        {
            float distance = position.magnitude;
            return distance < Radius - 16f || (distance < Radius + 8f && HasBumper(position));
        }

        public bool OpensBehind(Vector2 target, Vector2 pushDirection)
        {
            float along = Vector2.Dot(target, pushDirection);
            float forward = Mathf.Sqrt(Mathf.Max(0f, along * along + Radius * Radius - target.sqrMagnitude)) - along;
            return !HasBumper(target + pushDirection * Mathf.Max(0f, forward));
        }
    }
}
