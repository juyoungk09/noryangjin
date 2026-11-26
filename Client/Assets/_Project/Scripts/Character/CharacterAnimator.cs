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

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _movement = GetComponent<CharacterMovement>();
            _rb = GetComponent<Rigidbody2D>();
        }

        private void Update()
        {
            bool moving = _movement.IsGrounded && Mathf.Abs(_rb.linearVelocity.x) > _walkThreshold;
            _animator.SetBool(IsMovingId, moving);
        }

        public void PlayHurt() => _animator.SetTrigger(HurtId);

        public void SetDead(bool dead) => _animator.SetBool(DeadId, dead);
    }
}
