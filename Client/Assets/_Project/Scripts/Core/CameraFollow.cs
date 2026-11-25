using UnityEngine;

namespace Noryangjin.Core
{
    /// <summary>
    /// 대상(캐릭터, 나중에는 탄)을 부드럽게 따라가는 카메라.
    /// 맵 경계를 설정하면 카메라가 맵 밖을 비추지 않는다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform _target;
        [Tooltip("대상 기준 카메라 위치 (캐릭터보다 살짝 위를 보게)")]
        [SerializeField] private Vector2 _offset = new(0f, 2f);
        [Tooltip("따라가는 데 걸리는 시간 (작을수록 빠름)")]
        [SerializeField] private float _smoothTime = 0.15f;

        [Header("맵 경계 (선택)")]
        [SerializeField] private bool _clampToBounds;
        [Tooltip("월드 좌표 기준 맵 영역 (x, y = 왼쪽 아래, w, h = 크기)")]
        [SerializeField] private Rect _bounds = new(0f, -10f, 120f, 50f);

        private Camera _cam;
        private Vector3 _velocity;

        public Transform Target
        {
            get => _target;
            set => _target = value;
        }

        private void Awake() => _cam = GetComponent<Camera>();

        private void LateUpdate()
        {
            if (_target == null) return;

            var goal = new Vector3(_target.position.x + _offset.x, _target.position.y + _offset.y, transform.position.z);
            if (_clampToBounds) goal = Clamp(goal);
            transform.position = Vector3.SmoothDamp(transform.position, goal, ref _velocity, _smoothTime);
        }

        private Vector3 Clamp(Vector3 p)
        {
            float halfH = _cam.orthographicSize;
            float halfW = halfH * _cam.aspect;
            float minX = _bounds.xMin + halfW, maxX = _bounds.xMax - halfW;
            float minY = _bounds.yMin + halfH, maxY = _bounds.yMax - halfH;
            p.x = minX > maxX ? _bounds.center.x : Mathf.Clamp(p.x, minX, maxX);
            p.y = minY > maxY ? _bounds.center.y : Mathf.Clamp(p.y, minY, maxY);
            return p;
        }

        private void OnDrawGizmosSelected()
        {
            if (!_clampToBounds) return;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(_bounds.center, _bounds.size);
        }
    }
}
