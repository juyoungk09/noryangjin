using Noryangjin.Weapon;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Noryangjin.Terrain
{
    public class DebugExplodeOnClick : MonoBehaviour
    {
        [Tooltip("땅 파이는 반경 (칸)")]
        [SerializeField] private float _radius = 3f;
        [Tooltip("캐릭한테 들어가는 최대 데미지 (0이면 땅만 팜)")]
        [SerializeField] private int _damage = 30;
        [SerializeField] private float _knockback = 12f;

        private Camera _cam;

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.rightButton.wasPressedThisFrame) return;
            if (TerrainManager.Instance == null || !Noryangjin.Network.NetSession.IsAuthority) return;

            if (_cam == null) _cam = Camera.main;
            Vector2 world = _cam.ScreenToWorldPoint(mouse.position.ReadValue());

            if (_damage > 0) Combat.Explode(world, _radius, _radius * 1.4f, _damage, _knockback);
            else TerrainManager.Instance.Explode(world, _radius);
        }
    }
}
