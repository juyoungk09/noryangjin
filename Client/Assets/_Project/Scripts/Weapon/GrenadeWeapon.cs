using Noryangjin.Core;
using UnityEngine;

namespace Noryangjin.Weapon
{
    [CreateAssetMenu(menuName = "Noryangjin/Weapon/Grenade")]
    public class GrenadeWeapon : WeaponData
    {
        [Header("던지기")]
        public Sprite ProjectileSprite;
        public float MinSpeed = 5f;
        public float MaxSpeed = 24f;
        public float GravityScale = 2f;
        [Tooltip("바람 얼마나 받는지 (0이면 바람 무시)")]
        public float WindFactor = 1f;
        [Tooltip("수류탄 크기 (반지름, 칸)")]
        public float Radius = 0.3f;
        [Range(0f, 1f)] public float Bounciness = 0.45f;
        [Tooltip("이거보다 느리게 튕기면 바닥에 멈춤")]
        public float RestSpeed = 1.5f;
        public float Fuse = 3f;

        [Header("터질 때")]
        public float TerrainRadius = 3.2f;
        public float DamageRadius = 5.5f;
        public int MaxDamage = 45;
        public float Knockback = 14f;

        private void Reset()
        {
            DisplayName = "수류탄";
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
            GrenadeProjectile.Spawn(this, pos, vel, CurrentWind, user.Collider);
        }

        public override int Predict(WeaponUser user, Vector2 aimDir, float power, Vector2[] points)
        {
            Launch(user, aimDir, power, out Vector2 pos, out Vector2 vel);
            Vector2 accel = ProjectileSim.Acceleration(GravityScale, CurrentWind * WindFactor);
            return ProjectileSim.Predict(pos, vel, accel, Radius, user.Collider, points, 90, 3);
        }
    }
}
