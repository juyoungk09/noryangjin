using UnityEngine;

namespace Noryangjin.Character
{
    [RequireComponent(typeof(Animator), typeof(CharacterMovement))]
    public class CharacterAnimator : MonoBehaviour
    {
        private static readonly int IsMovingId = Animator.StringToHash("IsMoving");
        private static readonly int HurtId = Animator.StringToHash("Hurt");
        private static readonly int DeadId = Animator.StringToHash("Dead");

        [Tooltip("이거보다 빠르면 걷는 모션 나옴")]
        [SerializeField] private float _walkThreshold = 0.1f;

        private Animator _animator;
        private CharacterMovement _movement;
        private Rigidbody2D _rb;
        private float _lastX;
        private float _remoteSpeed;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _movement = GetComponent<CharacterMovement>();
            _rb = GetComponent<Rigidbody2D>();
            _lastX = transform.position.x;
        }

        private void Update()
        {
            bool moving;
            if (_movement.SimulationEnabled)
            {
                moving = _movement.IsGrounded && Mathf.Abs(_rb.linearVelocity.x) > _walkThreshold;
            }
            else
            {
                float dt = Mathf.Max(Time.deltaTime, 0.0001f);
                float speed = Mathf.Abs(transform.position.x - _lastX) / dt;
                _remoteSpeed = Mathf.Lerp(_remoteSpeed, speed, 0.3f);
                moving = _remoteSpeed > Mathf.Max(_walkThreshold, 0.5f);
            }
            _lastX = transform.position.x;
            _animator.SetBool(IsMovingId, moving);
        }

        public void PlayHurt() => _animator.SetTrigger(HurtId);

        public void SetDead(bool dead) => _animator.SetBool(DeadId, dead);
    }
}
