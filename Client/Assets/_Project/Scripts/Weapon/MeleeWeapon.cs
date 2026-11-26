using System.Collections.Generic;
using Noryangjin.Character;
using Noryangjin.Terrain;
using UnityEngine;

namespace Noryangjin.Weapon
{
    [CreateAssetMenu(menuName = "Noryangjin/Weapon/Melee")]
    public class MeleeWeapon : WeaponData
    {
        [Tooltip("몸 가운데부터 때리는 지점까지 거리")]
        public float Reach = 1.4f;
        [Tooltip("때리는 범위 반경")]
        public float HitRadius = 1.2f;
        public int Damage = 25;
        public float Knockback = 18f;
        [Tooltip("넉백을 위로 얼마나 띄울지 (0이면 조준 방향 그대로 날아감)")]
        public float UpwardBias = 0.7f;
        [Tooltip("0보다 크면 때린 데 땅을 이만큼 팜 (야전삽용)")]
        public float DigRadius = 0f;
        public Color SwingColor = new(1f, 1f, 1f, 0.9f);

        private static readonly HashSet<CharacterHealth> _hit = new();

        private void Reset()
        {
            DisplayName = "근접 무기";
            UsesCharge = false;
        }

        public override void Fire(WeaponUser user, Vector2 aimDir, float power)
        {
            Vector2 origin = user.AimOrigin;
            Vector2 center = origin + aimDir * Reach;

            Fx.Arc(origin, aimDir, Reach + HitRadius * 0.5f, 50f, SwingColor);

            _hit.Clear();
            foreach (Collider2D col in Physics2D.OverlapCircleAll(center, HitRadius))
            {
                if (col == user.Collider) continue;
                var target = col.GetComponentInParent<CharacterHealth>();
                if (target == null || target.Movement == user.Movement || !_hit.Add(target)) continue;

                Vector2 kb = (aimDir + Vector2.up * UpwardBias).normalized * Knockback;
                Combat.Hit(target, Damage, kb);
                Fx.Burst(target.Center, 6, 5f, new Color(1f, 1f, 0.7f), new Color(1f, 0.6f, 0.2f));
            }

            if (DigRadius > 0f && TerrainManager.Instance != null)
            {
                TerrainManager.Instance.Explode(center, DigRadius);
                Fx.Burst(center, 6, 4f, new Color(0.45f, 0.45f, 0.45f), new Color(0.3f, 0.3f, 0.3f));
            }
        }
    }
}
