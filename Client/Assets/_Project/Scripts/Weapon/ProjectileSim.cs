using System.Collections.Generic;
using UnityEngine;

namespace Noryangjin.Weapon
{
    public static class ProjectileSim
    {
        public const float Dt = 0.02f;

        private static readonly List<RaycastHit2D> _hits = new();
        private static readonly ContactFilter2D _filter = new() { useTriggers = false };

        public static Vector2 Acceleration(float gravityScale, float wind) =>
            Physics2D.gravity * gravityScale + new Vector2(wind, 0f);

        public static bool Step(ref Vector2 pos, ref Vector2 vel, Vector2 accel, float radius, float bounciness,
                                Collider2D ignore, out Vector2 hitPoint)
        {
            vel += accel * Dt;
            Vector2 move = vel * Dt;
            float dist = move.magnitude;
            hitPoint = default;

            if (dist > 1e-5f && CircleCast(pos, radius, move / dist, dist, ignore, out RaycastHit2D hit))
            {
                pos = hit.centroid + hit.normal * 0.01f;
                vel = Vector2.Reflect(vel, hit.normal) * bounciness;
                hitPoint = hit.point;
                return true;
            }

            pos += move;
            return false;
        }

        public static int Predict(Vector2 pos, Vector2 vel, Vector2 accel, float radius, Collider2D ignore,
                                  Vector2[] points, int maxSteps, int stepsPerPoint)
        {
            int count = 0;
            if (points.Length > 0) points[count++] = pos;

            for (int i = 1; i <= maxSteps && count < points.Length; i++)
            {
                bool hit = Step(ref pos, ref vel, accel, radius, 0f, ignore, out Vector2 hitPoint);
                if (hit)
                {
                    points[count++] = hitPoint;
                    break;
                }
                if (i % stepsPerPoint == 0) points[count++] = pos;
            }
            return count;
        }

        public static bool IsGrounded(Vector2 pos, float radius, Collider2D ignore) =>
            CircleCast(pos, radius, Vector2.down, 0.05f, ignore, out _);

        private static bool CircleCast(Vector2 origin, float radius, Vector2 dir, float dist, Collider2D ignore,
                                       out RaycastHit2D best)
        {
            int n = Physics2D.CircleCast(origin, radius, dir, _filter, _hits, dist);
            best = default;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                RaycastHit2D h = _hits[i];
                if (h.collider == ignore || h.collider.isTrigger) continue;
                if (Vector2.Dot(dir, h.normal) >= 0f) continue;
                if (h.distance >= bestDist) continue;
                best = h;
                bestDist = h.distance;
            }
            return bestDist < float.MaxValue;
        }

        public static bool StepUntilHit(ref Vector2 pos, ref Vector2 vel, Vector2 accel, float radius,
                                        Collider2D ignore, out RaycastHit2D hit)
        {
            vel += accel * Dt;
            Vector2 move = vel * Dt;
            float dist = move.magnitude;

            if (dist > 1e-5f && CircleCast(pos, radius, move / dist, dist, ignore, out hit))
            {
                pos = hit.centroid;
                return true;
            }

            hit = default;
            pos += move;
            return false;
        }
    }
}
