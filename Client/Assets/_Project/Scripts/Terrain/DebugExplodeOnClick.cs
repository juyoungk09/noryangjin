using UnityEngine;
using UnityEngine.InputSystem;

namespace Noryangjin.Terrain
{
    /// <summary>
    /// 테스트용: 마우스 오른쪽 클릭한 곳을 폭파한다. 무기가 생기면 지운다.
    /// 아무 오브젝트에나 붙이면 된다 (예: Terrain).
    /// </summary>
    public class DebugExplodeOnClick : MonoBehaviour
    {
        [Tooltip("폭발 반경 (칸)")]
        [SerializeField] private float _radius = 3f;

        private Camera _cam;

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.rightButton.wasPressedThisFrame) return;
            if (TerrainManager.Instance == null) return;

            if (_cam == null) _cam = Camera.main;
            Vector2 world = _cam.ScreenToWorldPoint(mouse.position.ReadValue());
            int removed = TerrainManager.Instance.Explode(world, _radius);
            Debug.Log($"[DebugExplode] {world} 반경 {_radius} → 블록 {removed}개 제거");
        }
    }
}
