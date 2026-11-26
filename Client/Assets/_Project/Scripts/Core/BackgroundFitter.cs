using UnityEngine;

namespace Noryangjin.Core
{
    [ExecuteAlways]
    [RequireComponent(typeof(SpriteRenderer))]
    public class BackgroundFitter : MonoBehaviour
    {
        [Tooltip("비워두면 메인 카메라 씀")]
        [SerializeField] private Camera _camera;
        [Tooltip("배경 길바닥을 이 높이에 맞춤 (지형 제일 낮은 데랑 같게)")]
        [SerializeField] private float _groundY = 10f;
        [Tooltip("화면 꽉 채우고 나서 더 키우는 배율 (1이면 딱 맞음)")]
        [SerializeField, Min(1f)] private float _extraScale = 1f;

        private SpriteRenderer _sr;

        public float GroundY
        {
            get => _groundY;
            set => _groundY = value;
        }

        private void OnEnable() => _sr = GetComponent<SpriteRenderer>();

        private void LateUpdate()
        {
            Camera cam = _camera != null ? _camera : Camera.main;
            if (cam == null || _sr == null || _sr.sprite == null || !cam.orthographic) return;

            float viewH = cam.orthographicSize * 2f;
            float viewW = viewH * cam.aspect;
            float camTop = cam.transform.position.y + cam.orthographicSize;
            float camBottom = cam.transform.position.y - cam.orthographicSize;

            float bottom = Mathf.Max(_groundY, camBottom);
            float needH = Mathf.Max(0.01f, camTop - bottom);

            Bounds local = _sr.sprite.bounds;
            float scale = Mathf.Max(viewW / local.size.x, needH / local.size.y) * _extraScale;
            transform.localScale = new Vector3(scale, scale, 1f);

            float x = cam.transform.position.x - local.center.x * scale;
            float y = _groundY - local.min.y * scale;
            transform.position = new Vector3(x, y, transform.position.z);
        }
    }
}
