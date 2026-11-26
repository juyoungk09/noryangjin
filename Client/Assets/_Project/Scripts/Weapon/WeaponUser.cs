using System;
using System.Collections.Generic;
using Noryangjin.Character;
using Noryangjin.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Noryangjin.Weapon
{
    [RequireComponent(typeof(CharacterMovement))]
    public class WeaponUser : MonoBehaviour
    {
        [SerializeField] private WeaponData[] _weapons = Array.Empty<WeaponData>();
        [SerializeField] private Sprite _crosshairSprite;
        [SerializeField] private float _crosshairDistance = 3f;

        public static event Action<WeaponUser, WeaponData> AnyFired;

        private CharacterMovement _movement;
        private CharacterHealth _health;
        private Collider2D _collider;
        private Rigidbody2D _rb;
        private Camera _cam;
        private Transform _crosshair;
        private int _current;

        public IReadOnlyList<WeaponData> Weapons => _weapons;
        public int CurrentIndex => _current;
        public WeaponData Current => _weapons.Length > 0 ? _weapons[_current] : null;
        public bool IsCharging { get; private set; }
        public float Power { get; private set; }
        public Vector2 AimDir { get; private set; } = Vector2.right;
        public Vector2 AimOrigin => _collider != null ? (Vector2)_collider.bounds.center : (Vector2)transform.position + Vector2.up * 1.4f;
        public Collider2D Collider => _collider;
        public CharacterMovement Movement => _movement;

        private void Awake()
        {
            _movement = GetComponent<CharacterMovement>();
            _health = GetComponent<CharacterHealth>();
            _collider = GetComponent<Collider2D>();
            _rb = GetComponent<Rigidbody2D>();
        }

        private void Start()
        {
            if (_crosshairSprite == null) return;
            var go = new GameObject("Crosshair");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _crosshairSprite;
            sr.sortingOrder = 45;
            _crosshair = go.transform;
            go.SetActive(false);
        }

        private bool IsControlled =>
            TeamManager.Instance != null ? TeamManager.Instance.Active == _movement : _movement.AcceptInput;

        private bool CanAttack =>
            IsControlled && (_health == null || !_health.IsDead) && !_movement.IsKnockedBack &&
            (TurnManager.Instance == null || TurnManager.Instance.CanAttack);

        private void Update()
        {
            bool canAttack = CanAttack && _weapons.Length > 0;
            if (_crosshair != null) _crosshair.gameObject.SetActive(canAttack);
            if (!canAttack)
            {
                IsCharging = false;
                Power = 0f;
                return;
            }

            UpdateAim();
            UpdateWeaponSelect();
            UpdateFire();
        }

        private void UpdateAim()
        {
            Mouse mouse = Mouse.current;
            if (_cam == null) _cam = Camera.main;
            if (mouse == null || _cam == null) return;

            Vector2 mouseWorld = _cam.ScreenToWorldPoint(mouse.position.ReadValue());
            Vector2 d = mouseWorld - AimOrigin;
            if (d.sqrMagnitude > 0.01f) AimDir = d.normalized;

            if (_crosshair != null) _crosshair.position = AimOrigin + AimDir * _crosshairDistance;

            if (Mathf.Abs(_rb.linearVelocity.x) < 0.1f) _movement.SetFacing(AimDir.x >= 0f ? 1 : -1);
        }

        private void UpdateWeaponSelect()
        {
            if (IsCharging) return;
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) Select(0);
                if (kb.digit2Key.wasPressedThisFrame) Select(1);
                if (kb.digit3Key.wasPressedThisFrame) Select(2);
            }
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll > 0.1f) Select((_current + _weapons.Length - 1) % _weapons.Length);
                else if (scroll < -0.1f) Select((_current + 1) % _weapons.Length);
            }
        }

        public void Select(int index)
        {
            if (index < 0 || index >= _weapons.Length || _weapons[index] == null) return;
            _current = index;
        }

        private void UpdateFire()
        {
            Mouse mouse = Mouse.current;
            WeaponData w = Current;
            if (mouse == null || w == null) return;

            if (w.UsesCharge)
            {
                if (mouse.leftButton.wasPressedThisFrame) { IsCharging = true; Power = 0f; }
                if (!IsCharging) return;

                Power = Mathf.Min(1f, Power + Time.deltaTime / Mathf.Max(0.05f, w.ChargeTime));
                if (mouse.leftButton.wasReleasedThisFrame || Power >= 1f) Fire(Power);
            }
            else if (mouse.leftButton.wasPressedThisFrame)
            {
                Fire(1f);
            }
        }

        private void Fire(float power)
        {
            WeaponData w = Current;
            IsCharging = false;
            Power = 0f;
            w.Fire(this, AimDir, power);
            AnyFired?.Invoke(this, w);
            if (TurnManager.Instance != null) TurnManager.Instance.NotifyAttacked();
        }

        public void SetWeapons(WeaponData[] weapons, Sprite crosshair)
        {
            _weapons = weapons;
            _crosshairSprite = crosshair;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => AnyFired = null;
    }
}
