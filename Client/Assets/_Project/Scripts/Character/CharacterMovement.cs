using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Noryangjin.Character
{
    /// <summary>
    /// 블록 지형 위 캐릭터 이동: 좌우 이동, 점프, 1칸 턱 자동 오르기.
    /// 입력은 프로젝트 전역 Input Actions(Player/Move, Player/Jump)를 사용한다.
    /// AcceptInput을 끄면 조작을 받지 않는다 (나중에 TurnManager가 현재 차례 캐릭터만 켬).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public class CharacterMovement : MonoBehaviour
    {
        [Header("이동")]
        [Tooltip("초당 이동 칸 수")]
        [SerializeField] private float _moveSpeed = 5f;
        [Tooltip("점프 시 위쪽 속도")]
        [SerializeField] private float _jumpSpeed = 11f;
        [Tooltip("공중에서 좌우 조작이 먹히는 정도 (0이면 공중 조작 없음)")]
        [SerializeField] private float _airControl = 20f;

        [Header("턱 오르기")]
        [Tooltip("자동으로 올라갈 수 있는 턱 높이 (1칸 = 1)")]
        [SerializeField] private float _stepHeight = 1.05f;
        [Tooltip("앞쪽을 검사하는 거리")]
        [SerializeField] private float _stepProbe = 0.1f;

        [Header("조작")]
        [SerializeField] private bool _acceptInput = true;

        [Header("디버그")]
        [Tooltip("Play 중 화면 왼쪽 위에 입력/이동 상태 표시")]
        [SerializeField] private bool _showDebug = true;

        private Rigidbody2D _rb;
        private CapsuleCollider2D _col;
        private SpriteRenderer _sprite;
        private InputAction _moveAction;
        private InputAction _jumpAction;

        private ContactFilter2D _groundFilter;
        private ContactFilter2D _solidFilter;
        private readonly List<Collider2D> _overlaps = new();

        private float _moveInput;
        private bool _jumpRequested;

        public bool IsGrounded { get; private set; }
        public int Facing { get; private set; } = 1; // 1 = 오른쪽, -1 = 왼쪽

        public bool AcceptInput
        {
            get => _acceptInput;
            set
            {
                _acceptInput = value;
                if (!value) { _moveInput = 0f; _jumpRequested = false; }
            }
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _col = GetComponent<CapsuleCollider2D>();
            _sprite = GetComponentInChildren<SpriteRenderer>();

            // 물리 설정 (인스펙터에서 깜빡해도 되도록 코드에서 고정)
            _rb.bodyType = RigidbodyType2D.Dynamic;
            _rb.freezeRotation = true;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            if (_col.sharedMaterial == null)
                _col.sharedMaterial = new PhysicsMaterial2D("NoFriction") { friction = 0f, bounciness = 0f }; // 벽에 달라붙지 않게

            // 발밑 접촉만 '땅'으로 인정 (접촉면이 위를 향할 때)
            _groundFilter = new ContactFilter2D();
            _groundFilter.SetNormalAngle(45f, 135f);
            _solidFilter = new ContactFilter2D { useTriggers = false };

            _moveAction = InputSystem.actions.FindAction("Player/Move", true);
            _jumpAction = InputSystem.actions.FindAction("Player/Jump", true);
        }

        private void OnEnable()
        {
            _moveAction.Enable();
            _jumpAction.Enable();
        }

        private static bool _inputChecked;

        private void Start()
        {
            // 진단: 조작 가능한 캐릭터가 하나도 없으면 알려준다 (한 번만)
            if (_inputChecked) return;
            _inputChecked = true;
            var all = FindObjectsByType<CharacterMovement>(FindObjectsSortMode.None);
            int controllable = 0;
            foreach (var m in all) if (m.AcceptInput) controllable++;
            if (controllable == 0)
                Debug.LogWarning($"[CharacterMovement] 조작 가능한 캐릭터가 없습니다. 캐릭터의 Accept Input을 체크하세요. (캐릭터 {all.Length}개)");
            else if (controllable > 1)
                Debug.LogWarning($"[CharacterMovement] 조작 가능한 캐릭터가 {controllable}개라서 같이 움직입니다. 하나만 Accept Input을 켜세요.");
        }

        private void OnGUI()
        {
            if (!_showDebug || !_acceptInput) return;
            Keyboard kb = Keyboard.current;
            string keys = kb == null ? "키보드 없음"
                : $"A:{(kb.aKey.isPressed ? "●" : "○")} D:{(kb.dKey.isPressed ? "●" : "○")} " +
                  $"←:{(kb.leftArrowKey.isPressed ? "●" : "○")} →:{(kb.rightArrowKey.isPressed ? "●" : "○")} " +
                  $"Space:{(kb.spaceKey.isPressed ? "●" : "○")}";
            string text =
                $"[{name}]\n" +
                $"키보드 직접: {keys}\n" +
                $"Move 액션: {_moveAction.ReadValue<Vector2>()}  (enabled: {_moveAction.enabled})\n" +
                $"땅에 닿음: {IsGrounded}   속도: {_rb.linearVelocity}\n" +
                $"위치: {_rb.position}   BodyType: {_rb.bodyType}  Simulated: {_rb.simulated}";
            GUI.color = Color.black;
            GUI.Label(new Rect(11, 11, 700, 100), text);
            GUI.color = Color.yellow;
            GUI.Label(new Rect(10, 10, 700, 100), text);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _inputChecked = false; // Domain Reload 꺼져 있어도 매 Play마다 다시 검사

        private void Update()
        {
            if (!_acceptInput) return;
            _moveInput = _moveAction.ReadValue<Vector2>().x;
            if (_jumpAction.WasPressedThisFrame()) _jumpRequested = true;
        }

        private void FixedUpdate()
        {
            IsGrounded = _rb.IsTouching(_groundFilter);

            float dir = Mathf.Abs(_moveInput) > 0.1f ? Mathf.Sign(_moveInput) : 0f;
            if (dir != 0f)
            {
                Facing = (int)dir;
                if (_sprite) _sprite.flipX = dir < 0f;
            }

            Vector2 v = _rb.linearVelocity;
            if (IsGrounded)
            {
                v.x = dir * _moveSpeed;           // 땅에서는 바로 멈추고 바로 출발
                if (dir != 0f) TryStepUp(dir);
                if (_jumpRequested) v.y = _jumpSpeed;
            }
            else if (dir != 0f)
            {
                // 공중에서는 속도를 덮어쓰지 않고 조금씩만 조절 (넉백이 유지되도록)
                v.x = Mathf.MoveTowards(v.x, dir * _moveSpeed, _airControl * Time.fixedDeltaTime);
            }

            _jumpRequested = false;
            _rb.linearVelocity = v;
        }

        /// <summary>앞이 1칸 턱으로 막혀 있고 그 위가 비어 있으면 올라간다.</summary>
        private void TryStepUp(float dir)
        {
            Bounds b = _col.bounds;

            // 1) 발 앞쪽 낮은 영역이 막혔는가
            var lowCenter = new Vector2(
                dir > 0f ? b.max.x + _stepProbe * 0.5f : b.min.x - _stepProbe * 0.5f,
                b.min.y + _stepHeight * 0.5f + 0.02f);
            var lowSize = new Vector2(_stepProbe, _stepHeight - 0.04f);
            if (!IsBlocked(lowCenter, lowSize)) return;

            // 2) 턱 높이만큼 올라간 위치에 몸 전체가 들어갈 공간이 있는가
            var upCenter = (Vector2)b.center + new Vector2(dir * _stepProbe, _stepHeight);
            var upSize = (Vector2)b.size - new Vector2(0.05f, 0.05f);
            if (IsBlocked(upCenter, upSize)) return;

            _rb.position += new Vector2(dir * _stepProbe, _stepHeight);
        }

        private bool IsBlocked(Vector2 center, Vector2 size)
        {
            int count = Physics2D.OverlapBox(center, size, 0f, _solidFilter, _overlaps);
            for (int i = 0; i < count; i++)
                if (_overlaps[i] != _col) return true;
            return false;
        }

        // 컴포넌트를 처음 붙였을 때 스프라이트 크기에 맞춰 콜라이더 크기를 자동 설정
        private void Reset()
        {
            var col = GetComponent<CapsuleCollider2D>();
            var sr = GetComponentInChildren<SpriteRenderer>();
            if (col == null || sr == null || sr.sprite == null) return;

            Bounds sb = sr.sprite.bounds;
            col.direction = CapsuleDirection2D.Vertical;
            col.size = new Vector2(sb.size.x * 0.8f, sb.size.y * 0.95f);
            col.offset = new Vector2(sb.center.x, sb.min.y + col.size.y * 0.5f);
        }

#if UNITY_EDITOR
        // Scene 창에서 턱 검사 영역 보기
        private void OnDrawGizmosSelected()
        {
            var col = GetComponent<CapsuleCollider2D>();
            if (col == null) return;
            Bounds b = col.bounds;
            Gizmos.color = Color.yellow;
            foreach (float dir in new[] { 1f, -1f })
            {
                var c = new Vector2(
                    dir > 0f ? b.max.x + _stepProbe * 0.5f : b.min.x - _stepProbe * 0.5f,
                    b.min.y + _stepHeight * 0.5f + 0.02f);
                Gizmos.DrawWireCube(c, new Vector3(_stepProbe, _stepHeight - 0.04f, 0f));
            }
        }
#endif
    }
}
