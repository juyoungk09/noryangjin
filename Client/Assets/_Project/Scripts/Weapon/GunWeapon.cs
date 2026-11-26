using System.Collections;
using Noryangjin.Character;
using Noryangjin.Terrain;
using UnityEngine;

namespace Noryangjin.Weapon
{
    [CreateAssetMenu(menuName = "Noryangjin/Weapon/Gun")]
    public class GunWeapon : WeaponData
    {
        public int Shots = 3;
        public float ShotInterval = 0.12f;
        [Tooltip("한 발마다 랜덤으로 퍼지는 각도 (±도)")]
        public float Spread = 2.5f;
        public float Range = 45f;
        public int Damage = 10;
        public float Knockback = 5f;
        [Tooltip("맞은 땅 파이는 반경")]
        public float TerrainRadius = 0.9f;

        private void Reset()
        {
            DisplayName = "총";
            UsesCharge = false;
        }

        public override void Fire(WeaponUser user, Vector2 aimDir, float power)
        {
            user.StartCoroutine(Burst(user, aimDir));
        }

        private IEnumerator Burst(WeaponUser user, Vector2 aimDir)
        {
            for (int i = 0; i < Shots; i++)
            {
                Vector2 dir = Fx.Rotate(aimDir, Random.Range(-Spread, Spread));
                Vector2 origin = user.AimOrigin + dir * 0.8f;

                if (Combat.Raycast(origin, dir, Range, user.Collider, out RaycastHit2D hit))
                {
                    Fx.Line(origin, hit.point, new Color(1f, 0.95f, 0.6f), 0.12f);
                    var target = hit.collider.GetComponentInParent<CharacterHealth>();
                    if (target != null)
                    {
                        Combat.Hit(target, Damage, (dir + Vector2.up * 0.3f).normalized * Knockback);
                        Fx.Burst(hit.point, 5, 4f, new Color(0.9f, 0.2f, 0.2f), new Color(0.6f, 0.1f, 0.1f));
                    }
                    else if (TerrainManager.Instance != null)
                    {
                        TerrainManager.Instance.Explode(hit.point + dir * 0.3f, TerrainRadius);
                        Fx.Burst(hit.point, 4, 4f, new Color(0.45f, 0.45f, 0.45f), new Color(0.3f, 0.3f, 0.3f));
                    }
                }
                else
                {
                    Fx.Line(origin, origin + dir * Range, new Color(1f, 0.95f, 0.6f), 0.12f);
                }

                yield return new WaitForSeconds(ShotInterval);
            }
        }
    }
}
