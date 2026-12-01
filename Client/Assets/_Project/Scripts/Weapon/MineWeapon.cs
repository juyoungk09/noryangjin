using UnityEngine;

namespace Noryangjin.Weapon
{
    [CreateAssetMenu(menuName = "Noryangjin/Weapon/Mine")]
    public class MineWeapon : WeaponData
    {
        [Tooltip("발밑에서 바라보는 방향으로 얼마나 앞에 놓을지 (칸)")]
        public float PlaceDistance = 1.3f;

        private void Reset()
        {
            DisplayName = "지뢰";
            UsesCharge = false;
        }

        public override void Fire(WeaponUser user, Vector2 aimDir, float power)
        {
            if (FieldItems.Instance == null) return;
            float dir = aimDir.x >= 0f ? 1f : -1f;
            Vector3 feet = user.transform.position;
            FieldItems.Instance.SpawnMine(new Vector2(feet.x + dir * PlaceDistance, feet.y + 0.5f));
            Fx.Burst(new Vector2(feet.x + dir * PlaceDistance, feet.y), 4, 2f, new Color(0.5f, 0.5f, 0.45f), new Color(0.3f, 0.3f, 0.3f));
        }
    }
}
