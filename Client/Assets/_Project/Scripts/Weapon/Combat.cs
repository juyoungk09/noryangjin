using System.Collections.Generic;
using Noryangjin.Character;
using Noryangjin.Terrain;
using UnityEngine;

namespace Noryangjin.Weapon
{
    public static class Combat
    {
        private static readonly HashSet<CharacterHealth> _hitOnce = new();

        public static void Explode(Vector2 pos, float terrainRadius, float damageRadius, int maxDamage, float knockback)
        {
            if (TerrainManager.Instance != null && terrainRadius > 0f)
                TerrainManager.Instance.Explode(pos, terrainRadius);

            _hitOnce.Clear();
            foreach (Collider2D col in Physics2D.OverlapCircleAll(pos, damageRadius))
            {
                var h = col.GetComponentInParent<CharacterHealth>();
                if (h == null || !_hitOnce.Add(h)) continue;

                Vector2 toTarget = h.Center - pos;
                float t = Mathf.Clamp01(toTarget.magnitude / damageRadius);
                int damage = Mathf.RoundToInt(maxDamage * (1f - t));

                Vector2 dir = toTarget.sqrMagnitude < 0.01f ? Vector2.up : toTarget.normalized;
                dir = (dir + Vector2.up * 0.5f).normalized;
                h.TakeDamage(damage);
                h.Knockback(dir * knockback * (1f - t * 0.6f));
            }

            Fx.Burst(pos, 14, 9f, new Color(1f, 0.85f, 0.3f), new Color(1f, 0.35f, 0.1f));
            Fx.Burst(pos, 8, 4f, new Color(0.5f, 0.5f, 0.5f), new Color(0.25f, 0.25f, 0.25f));
        }

        public static void Hit(CharacterHealth target, int damage, Vector2 knockbackVelocity)
        {
            if (target == null) return;
            target.TakeDamage(damage);
            target.Knockback(knockbackVelocity);
        }

        public static bool Raycast(Vector2 origin, Vector2 dir, float range, Collider2D ignore, out RaycastHit2D hit)
        {
            RaycastHit2D[] hits = Physics2D.RaycastAll(origin, dir, range);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit2D h in hits)
            {
                if (h.collider == ignore || h.collider.isTrigger) continue;
                hit = h;
                return true;
            }
            hit = default;
            return false;
        }
    }
}
