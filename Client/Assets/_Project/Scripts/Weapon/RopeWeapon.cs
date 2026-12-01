using Noryangjin.Character;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Noryangjin.Weapon
{
    [CreateAssetMenu(menuName = "Noryangjin/Weapon/Rope")]
    public class RopeWeapon : GadgetWeapon
    {
        [Tooltip("갈고리 닿는 최대 거리 = 로프 최대 길이 (칸)")]
        public float MaxLength = 13f;

        private void Reset()
        {
            DisplayName = "갈고리 로프";
            UsesCharge = false;
            MaxUses = 3;
        }

        public override bool Activate(WeaponUser user, Vector2 aimDir)
        {
            Vector2 dir = aimDir.sqrMagnitude > 0.0001f ? aimDir.normalized : Vector2.up;
            Vector2 origin = user.AimOrigin;

            RaycastHit2D[] hits = Physics2D.RaycastAll(origin, dir, MaxLength);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit2D hit in hits)
            {
                if (hit.collider == user.Collider || hit.collider.isTrigger) continue;
                if (hit.collider.GetComponentInParent<CharacterHealth>() != null) continue;
                if (hit.collider.GetComponentInParent<Tilemap>() == null) break;

                // 블록 안쪽으로 살짝 들어간 지점에 고정
                user.Movement.AttachRope(hit.point, hit.point - hit.normal * 0.25f, MaxLength);
                Fx.Burst(hit.point, 4, 2f, new Color(0.6f, 0.6f, 0.6f), new Color(0.35f, 0.35f, 0.35f));
                return true;
            }

            Fx.Line(origin, origin + dir * MaxLength, new Color(0.55f, 0.4f, 0.25f, 0.6f), 0.08f);
            return false;
        }
    }
}
