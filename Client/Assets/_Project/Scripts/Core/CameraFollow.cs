using UnityEngine;

namespace Noryangjin.Core
{
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform _target;
        [Tooltip("캐릭 기준으로 카메라를 얼마나 옮길지 (살짝 위 보게)")]
        [SerializeField] private Vector2 _offset = new(0f, 2f);
        [Tooltip("따라가는 데 걸리는 시간 (작을수록 빨리 붙음)")]
        [SerializeField] private float _smoothTime = 0.15f;

        [Header("맵 경계 (안 써도 됨)")]
        [SerializeField] private bool _clampToBounds;
        [Tooltip("카메라가 못 벗어나는 범위 (x, y는 왼쪽 아래, w, h는 크기)")]
        [SerializeField] private Rect _bounds = new(0f, -10f, 100f, 50f);

        private Camera _cam;
        private Vector3 _velocity;

        public Rect Bounds
        {
            get => _bounds;
            set => _bounds = value;
        }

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
