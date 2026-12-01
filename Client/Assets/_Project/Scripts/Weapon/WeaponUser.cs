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
        [Tooltip("궤적 미리보기 점 개수")]
        [SerializeField] private int _previewDots = 32;

        public static event Action<WeaponUser, WeaponData> AnyFired;

        private static Sprite _dotSprite;
        private Vector2[] _previewPoints;
        private SpriteRenderer[] _dots;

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
            CreatePreviewDots();
            if (_crosshairSprite == null) return;
            var go = new GameObject("Crosshair");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _crosshairSprite;
            sr.sortingOrder = 45;
            _crosshair = go.transform;
            go.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_dots == null) return;
            foreach (SpriteRenderer d in _dots)
                if (d != null) Destroy(d.gameObject);
        }

        private void CreatePreviewDots()
        {
            if (_dotSprite == null)
                _dotSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 16f);

            _previewPoints = new Vector2[_previewDots];
            _dots = new SpriteRenderer[_previewDots];
            for (int i = 0; i < _previewDots; i++)
            {
                var go = new GameObject("PreviewDot");
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _dotSprite;
                sr.sortingOrder = 44;
                go.SetActive(false);
                _dots[i] = sr;
            }
        }

        private void UpdatePreview(bool canAttack)
        {
            if (_dots == null) return;
            WeaponData w = Current;
            int count = 0;
            if (canAttack && IsCharging && w != null && w.HasPreview)
                count = w.Predict(this, AimDir, Power, _previewPoints);

            for (int i = 0; i < _dots.Length; i++)
            {
                bool show = i < count;
                _dots[i].gameObject.SetActive(show);
                if (!show) continue;

                bool last = i == count - 1;
                _dots[i].transform.position = _previewPoints[i];
                _dots[i].transform.localScale = Vector3.one * (last ? 2f : 1f);
                _dots[i].color = last ? new Color(1f, 0.35f, 0.3f) : new Color(1f, 1f, 1f, 1f - 0.6f * i / count);
            }
        }

        private bool IsControlled =>
            TeamManager.Instance != null
                ? TeamManager.Instance.Active == _movement && TeamManager.Instance.IsLocallyControlled(_movement)
                : _movement.AcceptInput;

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
                UpdatePreview(false);
                return;
            }

            UpdateAim();
            UpdateWeaponSelect();
            UpdateFire();
            UpdatePreview(true);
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
                if (kb.digit4Key.wasPressedThisFrame) Select(3);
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
            bool changed = _current != index;
            _current = index;
            if (changed && Noryangjin.Network.NetSession.IsClientOnly && IsControlled && Noryangjin.Network.MatchNet.Instance != null)
                Noryangjin.Network.MatchNet.Instance.RequestSelect(index);
        }

        public void FireFromNetwork(int index, Vector2 aim, float power)
        {
            if (TurnManager.Instance != null && !TurnManager.Instance.CanAttack) return;
            if (_health != null && _health.IsDead) return;
            Select(index);
            if (aim.sqrMagnitude > 0.0001f) AimDir = aim.normalized;
            _movement.SetFacing(AimDir.x >= 0f ? 1 : -1);
            Fire(power);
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
            if (Noryangjin.Network.NetSession.IsClientOnly)
            {
                if (Noryangjin.Network.MatchNet.Instance != null)
                    Noryangjin.Network.MatchNet.Instance.RequestFire(_current, AimDir, power);
                return;
            }
            if (w is GadgetWeapon gadget)
            {
                UseGadget(gadget);
                return;
            }
            w.Fire(this, AimDir, power);
            AnyFired?.Invoke(this, w);
            if (TurnManager.Instance != null) TurnManager.Instance.NotifyAttacked();
        }

        public int Team => _health != null ? _health.Team : 0;

        public int UsesLeft(int index) =>
            index >= 0 && index < _weapons.Length && _weapons[index] is GadgetWeapon g ? GadgetUses.Left(Team, index, g.MaxUses) : -1;

        private void UseGadget(GadgetWeapon gadget)
        {
            int turn = TurnManager.Instance != null ? TurnManager.Instance.TurnNumber : 0;
            if (!GadgetUses.CanUse(Team, _current, gadget.MaxUses, turn)) return;
            if (gadget.Activate(this, AimDir)) GadgetUses.Commit(Team, _current, gadget.MaxUses, turn);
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
