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
        [Tooltip("최대 데미지 (파워 꽉 채웠을 때)")]
        public int Damage = 25;
        [Tooltip("파워 0일 때 데미지 (모으기 켰을 때만 씀)")]
        public int MinDamage = 25;
        [Tooltip("최대 넉백 (파워 꽉 채웠을 때)")]
        public float Knockback = 18f;
        [Tooltip("파워 0일 때 넉백 (모으기 켰을 때만 씀)")]
        public float MinKnockback = 18f;
        [Tooltip("넉백을 위로 얼마나 띄울지 (0이면 조준 방향 그대로 날아감)")]
        public float UpwardBias = 0.7f;

        [Header("땅 파기 (0이면 안 팜)")]
        [Tooltip("파는 굵기 (반지름, 칸)")]
        public float DigRadius = 0f;
        [Tooltip("조준 방향으로 파는 길이 (칸). 0이면 때린 자리만 동그랗게 팜")]
        public float DigLength = 0f;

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
            float p = UsesCharge ? Mathf.Clamp01(power) : 1f;
            int damage = Mathf.RoundToInt(Mathf.Lerp(UsesCharge ? MinDamage : Damage, Damage, p));
            float knockback = Mathf.Lerp(UsesCharge ? MinKnockback : Knockback, Knockback, p);

            Fx.Arc(origin, aimDir, Reach + HitRadius * 0.5f, 50f + 30f * p, SwingColor);

            _hit.Clear();
            foreach (Collider2D col in Physics2D.OverlapCircleAll(center, HitRadius))
            {
                if (col == user.Collider) continue;
                var target = col.GetComponentInParent<CharacterHealth>();
                if (target == null || target.Movement == user.Movement || !_hit.Add(target)) continue;

                Vector2 kb = (aimDir + Vector2.up * UpwardBias).normalized * knockback;
                Combat.Hit(target, damage, kb);
                Fx.Burst(target.Center, 6 + Mathf.RoundToInt(10 * p), 5f + 5f * p, new Color(1f, 1f, 0.7f), new Color(1f, 0.6f, 0.2f));
            }

            Dig(origin, center, aimDir);
        }

        private void Dig(Vector2 origin, Vector2 center, Vector2 aimDir)
        {
            if (DigRadius <= 0f || TerrainManager.Instance == null) return;

            if (DigLength > 0f)
            {
                Vector2 from = origin + aimDir * 0.8f;
                Vector2 to = from + aimDir * DigLength;
                TerrainManager.Instance.DigLine(from, to, DigRadius);
                for (float d = 0f; d <= DigLength; d += 1.5f)
                    Fx.Burst(from + aimDir * d, 3, 4f, new Color(0.45f, 0.45f, 0.45f), new Color(0.3f, 0.3f, 0.3f));
            }
            else
            {
                TerrainManager.Instance.Explode(center, DigRadius);
                Fx.Burst(center, 6, 4f, new Color(0.45f, 0.45f, 0.45f), new Color(0.3f, 0.3f, 0.3f));
            }
        }
    }
}
