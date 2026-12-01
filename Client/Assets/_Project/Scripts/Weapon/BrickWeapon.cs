using Noryangjin.Core;
using UnityEngine;

namespace Noryangjin.Weapon
{
    [CreateAssetMenu(menuName = "Noryangjin/Weapon/Brick")]
    public class BrickWeapon : WeaponData
    {
        [Header("던지기")]
        public Sprite ProjectileSprite;
        public float MinSpeed = 6f;
        public float MaxSpeed = 24f;
        public float GravityScale = 2f;
        [Tooltip("바람 얼마나 받는지 (0이면 바람 무시)")]
        public float WindFactor = 0.5f;
        [Tooltip("벽돌 크기 (반지름, 칸)")]
        public float Radius = 0.25f;

        [Header("맞았을 때")]
        [Tooltip("캐릭한테 바로 맞으면 들어가는 데미지")]
        public int Damage = 20;
        public float Knockback = 6f;
        [Tooltip("맞은 자리 땅 파이는 반경 (칸)")]
        public float TerrainRadius = 0.8f;

        private void Reset()
        {
            DisplayName = "벽돌";
            UsesCharge = true;
        }

        public override bool HasPreview => true;

        private static float CurrentWind => TurnManager.Instance != null ? TurnManager.Instance.Wind : 0f;

        private void Launch(WeaponUser user, Vector2 aimDir, float power, out Vector2 pos, out Vector2 vel)
        {
            pos = user.AimOrigin + aimDir * 1.1f;
            vel = aimDir * Mathf.Lerp(MinSpeed, MaxSpeed, power);
        }

        public override void Fire(WeaponUser user, Vector2 aimDir, float power)
        {
            Launch(user, aimDir, power, out Vector2 pos, out Vector2 vel);
            BrickProjectile.Spawn(this, pos, vel, CurrentWind, user.Collider);
        }

        public override int Predict(WeaponUser user, Vector2 aimDir, float power, Vector2[] points)
        {
            Launch(user, aimDir, power, out Vector2 pos, out Vector2 vel);
            Vector2 accel = ProjectileSim.Acceleration(GravityScale, CurrentWind * WindFactor);
            return ProjectileSim.Predict(pos, vel, accel, Radius, user.Collider, points, 90, 3);
        }
    }
}
