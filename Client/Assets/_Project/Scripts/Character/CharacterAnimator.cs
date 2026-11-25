using UnityEngine;

namespace Noryangjin.Character
{
    /// <summary>
    /// 이동 상태를 Animator 파라미터로 전달한다.
    /// Animator 파라미터: IsMoving(bool), Hurt(trigger), Dead(bool)
    /// 상태: Idle(기본) ↔ Walk, Any → Hurt → Idle, Any → Dead
    /// </summary>
    [RequireComponent(typeof(Animator), typeof(CharacterMovement))]
    public class CharacterAnimator : MonoBehaviour
    {
        private static readonly int IsMovingId = Animator.StringToHash("IsMoving");
        private static readonly int HurtId = Animator.StringToHash("Hurt");
        private static readonly int DeadId = Animator.StringToHash("Dead");

        [Tooltip("이 속도보다 빠르게 움직이면 걷는 애니메이션")]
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

        /// <summary>맞았을 때 잠깐 피격 모션</summary>
        public void PlayHurt() => _animator.SetTrigger(HurtId);

        /// <summary>사망 모션 (true) / 되살리기 (false)</summary>
        public void SetDead(bool dead) => _animator.SetBool(DeadId, dead);
    }
}
