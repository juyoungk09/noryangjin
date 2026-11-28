using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Noryangjin.Character
{
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public class CharacterMovement : MonoBehaviour
    {
        [Header("이동")]
        [Tooltip("1초에 몇 칸 가는지")]
        [SerializeField] private float _moveSpeed = 5f;
        [Tooltip("점프할 때 위로 튀는 속도")]
        [SerializeField] private float _jumpSpeed = 11f;
        [Tooltip("공중에서 좌우 얼마나 먹히는지 (0이면 공중에선 못 움직임)")]
        [SerializeField] private float _airControl = 20f;

        [Header("턱 넘기")]
        [Tooltip("알아서 올라가는 턱 높이 (1이 1칸)")]
        [SerializeField] private float _stepHeight = 1.05f;
        [Tooltip("앞에 막혔는지 보는 거리")]
        [SerializeField] private float _stepProbe = 0.1f;

        [Header("조작")]
        [SerializeField] private bool _acceptInput = true;

        [Header("디버그용")]
        [Tooltip("켜면 플레이 중에 왼쪽 위에 입력이랑 속도 뜸")]
        [SerializeField] private bool _showDebug = false;

        [Header("넉백")]
        [Tooltip("넉백 맞고 땅에서 미끄러지는 거 멈추는 세기 (클수록 빨리 멈춤)")]
        [SerializeField] private float _knockbackGroundDecel = 18f;
        [Tooltip("넉백 맞고 최소 이만큼은 조작 안 됨")]
        [SerializeField] private float _knockbackMinTime = 0.25f;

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
        private float _knockbackTimer;
        private float _remoteMove;

        public bool SimulationEnabled { get; set; } = true;
        public bool UseRemoteInput { get; set; }

        public void SetRemoteMove(float move) => _remoteMove = Mathf.Clamp(move, -1f, 1f);

        public void RemoteJump()
        {
            if (_acceptInput) _jumpRequested = true;
        }

        public void ClearRemoteInput()
        {
            _remoteMove = 0f;
            if (UseRemoteInput) _moveInput = 0f;
        }

        public bool IsGrounded { get; private set; }
        public int Facing { get; private set; } = 1;
        public bool IsKnockedBack { get; private set; }
        public bool IsSettled => !IsKnockedBack && (_rb.IsSleeping() || _rb.linearVelocity.sqrMagnitude < 0.05f);

        public void ApplyKnockback(Vector2 velocity)
        {
            _rb.WakeUp();
            _rb.linearVelocity = velocity;
            IsKnockedBack = true;
            _knockbackTimer = _knockbackMinTime;
        }

        public void SetFacing(int dir)
        {
            if (dir == 0) return;
            Facing = dir > 0 ? 1 : -1;
            if (_sprite) _sprite.flipX = Facing < 0;
        }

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

            _rb.bodyType = RigidbodyType2D.Dynamic;
            _rb.freezeRotation = true;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            if (_col.sharedMaterial == null)
                _col.sharedMaterial = new PhysicsMaterial2D("NoFriction") { friction = 0f, bounciness = 0f };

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
            if (_inputChecked || Noryangjin.Network.NetSession.IsNetworked) return;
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
        private static void ResetStatics() => _inputChecked = false;

        private void Update()
        {
            if (!_acceptInput) return;
            if (UseRemoteInput)
            {
                _moveInput = _remoteMove;
                return;
            }
            _moveInput = _moveAction.ReadValue<Vector2>().x;
            if (_jumpAction.WasPressedThisFrame()) _jumpRequested = true;
        }

        private void FixedUpdate()
        {
            if (!SimulationEnabled) return;
            IsGrounded = _rb.IsTouching(_groundFilter);

            if (IsKnockedBack)
            {
                _knockbackTimer -= Time.fixedDeltaTime;
                Vector2 kv = _rb.linearVelocity;
                if (IsGrounded) kv.x = Mathf.MoveTowards(kv.x, 0f, _knockbackGroundDecel * Time.fixedDeltaTime);
                _rb.linearVelocity = kv;
                if (_knockbackTimer <= 0f && IsGrounded && Mathf.Abs(kv.x) < 0.3f && Mathf.Abs(kv.y) < 0.5f)
                    IsKnockedBack = false;
                _jumpRequested = false;
                return;
            }

            float dir = Mathf.Abs(_moveInput) > 0.1f ? Mathf.Sign(_moveInput) : 0f;
            if (dir != 0f)
            {
                Facing = (int)dir;
                if (_sprite) _sprite.flipX = dir < 0f;
            }

            Vector2 v = _rb.linearVelocity;
            if (IsGrounded)
            {
                v.x = dir * _moveSpeed;
                if (dir != 0f) TryStepUp(dir);
                if (_jumpRequested) v.y = _jumpSpeed;
            }
            else if (dir != 0f)
            {
                v.x = Mathf.MoveTowards(v.x, dir * _moveSpeed, _airControl * Time.fixedDeltaTime);
            }

            _jumpRequested = false;
            _rb.linearVelocity = v;
        }

        private void TryStepUp(float dir)
        {
            Bounds b = _col.bounds;

            var lowCenter = new Vector2(
                dir > 0f ? b.max.x + _stepProbe * 0.5f : b.min.x - _stepProbe * 0.5f,
                b.min.y + _stepHeight * 0.5f + 0.02f);
            var lowSize = new Vector2(_stepProbe, _stepHeight - 0.04f);
            if (!IsBlocked(lowCenter, lowSize)) return;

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
