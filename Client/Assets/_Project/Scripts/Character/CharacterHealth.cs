using System;
using System.Collections.Generic;
using UnityEngine;

namespace Noryangjin.Character
{
    [RequireComponent(typeof(CharacterMovement))]
    public class CharacterHealth : MonoBehaviour
    {
        [SerializeField] private int _maxHp = 100;
        [Tooltip("이 높이보다 밑으로 떨어지면 바로 죽음 (맵 바닥이 0)")]
        [SerializeField] private float _deathY = -2f;

        [Header("낙하 데미지")]
        [Tooltip("이 높이(칸)까지는 떨어져도 안 다침")]
        [SerializeField] private float _safeFallHeight = 4f;
        [Tooltip("안전 높이 넘어서 1칸당 데미지")]
        [SerializeField] private float _fallDamagePerCell = 5f;
        [SerializeField] private int _maxFallDamage = 50;
        [Tooltip("콩콩이 타고 있을 때 낙뎀을 이걸로 나눈 몫만 받음")]
        [SerializeField] private int _pogoFallDivisor = 5;

        public static readonly List<CharacterHealth> All = new();
        public static event Action<CharacterHealth, int> AnyDamaged;
        public static event Action<CharacterHealth, bool> AnyDied;
        public static event Action<CharacterHealth, int> AnyHealed;

        public void Heal(int amount)
        {
            if (IsMirror || IsDead || amount <= 0) return;
            int before = Hp;
            Hp = Mathf.Min(_maxHp, Hp + amount);
            if (Hp > before) AnyHealed?.Invoke(this, Hp - before);
        }

        public int Hp { get; private set; }
        public int MaxHp => _maxHp;
        public bool IsDead { get; private set; }
        public int Team { get; set; } = -1;

        public CharacterMovement Movement { get; private set; }
        private CharacterAnimator _animator;
        private Collider2D _collider;

        public Vector2 Center => _collider != null ? (Vector2)_collider.bounds.center : (Vector2)transform.position + Vector2.up * 1.4f;

        private void Awake()
        {
            Hp = _maxHp;
            Movement = GetComponent<CharacterMovement>();
            _animator = GetComponent<CharacterAnimator>();
            _collider = GetComponent<Collider2D>();
            Movement.Landed += OnLanded;
        }

        private void OnDestroy()
        {
            if (Movement != null) Movement.Landed -= OnLanded;
        }

        private void OnLanded(float dropHeight)
        {
            float over = dropHeight - _safeFallHeight;
            if (over <= 0f) return;
            int damage = Mathf.Min(_maxFallDamage, Mathf.RoundToInt(over * _fallDamagePerCell));
            if (Movement.Gadget == CharacterMovement.GadgetMode.Pogo) damage /= _pogoFallDivisor;
            TakeDamage(damage);
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public bool IsMirror { get; set; }

        private void Update()
        {
            if (IsMirror) return;
            if (!IsDead && transform.position.y < _deathY) Die(fell: true);
        }

        public void ApplyRemote(int hp, bool dead)
        {
            if (hp < Hp)
            {
                int damage = Hp - hp;
                Hp = hp;
                AnyDamaged?.Invoke(this, damage);
                if (!dead && _animator != null) _animator.PlayHurt();
            }
            else
            {
                if (hp > Hp) AnyHealed?.Invoke(this, hp - Hp);
                Hp = hp;
            }

            if (dead && !IsDead)
            {
                IsDead = true;
                Movement.AcceptInput = false;
                if (_animator != null) _animator.SetDead(true);
                AnyDied?.Invoke(this, false);
            }
        }

        public void ApplyFell()
        {
            if (!IsDead)
            {
                IsDead = true;
                Hp = 0;
                AnyDied?.Invoke(this, true);
            }
            gameObject.SetActive(false);
        }

        public void TakeDamage(int amount)
        {
            if (IsMirror || IsDead || amount <= 0) return;
            Hp = Mathf.Max(0, Hp - amount);
            AnyDamaged?.Invoke(this, amount);
            if (Hp == 0) Die(fell: false);
            else if (_animator != null) _animator.PlayHurt();
        }

        public void Knockback(Vector2 velocity)
        {
            if (!gameObject.activeInHierarchy) return;
            Movement.ApplyKnockback(velocity);
        }

        private void Die(bool fell)
        {
            IsDead = true;
            Hp = 0;
            Movement.AcceptInput = false;
            if (_animator != null) _animator.SetDead(true);
            Debug.Log($"[CharacterHealth] {name} {(fell ? "추락사" : "사망")}");
            AnyDied?.Invoke(this, fell);
            if (fell) gameObject.SetActive(false);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
            AnyDamaged = null;
            AnyDied = null;
            AnyHealed = null;
        }
    }
}
