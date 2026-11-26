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
        [Range(0f, 1f)] public float Bounciness = 0.45f;
        public float Fuse = 3f;

        [Header("터질 때")]
        public float TerrainRadius = 2.5f;
        public float DamageRadius = 4f;
        public int MaxDamage = 45;
        public float Knockback = 14f;

        private void Reset()
        {
            DisplayName = "수류탄";
            UsesCharge = true;
        }

        public override void Fire(WeaponUser user, Vector2 aimDir, float power)
        {
            Vector2 start = user.AimOrigin + aimDir * 1.1f;
            Vector2 velocity = aimDir * Mathf.Lerp(MinSpeed, MaxSpeed, power);
            GrenadeProjectile.Spawn(this, start, velocity, user.Collider);
        }
    }
}
