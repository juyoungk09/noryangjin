using Noryangjin.Character;
using Noryangjin.Core;
using Unity.Netcode;
using UnityEngine;

namespace Noryangjin.Network
{
    [RequireComponent(typeof(CharacterMovement), typeof(CharacterHealth))]
    public class NetCharacter : NetworkBehaviour
    {
        private readonly NetworkVariable<int> _team = new(-1);
        private readonly NetworkVariable<int> _member = new(0);
        private readonly NetworkVariable<int> _hp = new(100);
        private readonly NetworkVariable<bool> _dead = new(false);
        private readonly NetworkVariable<bool> _flipX = new(false);
        private readonly NetworkVariable<int> _gadget = new(0);
        private readonly NetworkVariable<Vector2> _ropeAnchor = new(Vector2.zero);

        private CharacterMovement _movement;
        private CharacterHealth _health;
        private SpriteRenderer _sprite;
        private Rigidbody2D _rb;

        public int Team => _team.Value;

        private void Awake()
        {
            _movement = GetComponent<CharacterMovement>();
            _health = GetComponent<CharacterHealth>();
            _sprite = GetComponentInChildren<SpriteRenderer>();
            _rb = GetComponent<Rigidbody2D>();
        }

        public void SetIdentity(int team, int member)
        {
            _team.Value = team;
            _member.Value = member;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) return;

            _rb.linearVelocity = Vector2.zero;
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.interpolation = RigidbodyInterpolation2D.None;
            _movement.SimulationEnabled = false;
            _movement.AcceptInput = false;
            _health.IsMirror = true;
            _health.Team = _team.Value;

            _hp.OnValueChanged += OnHealthChanged;
            _dead.OnValueChanged += OnDeadChanged;
            _flipX.OnValueChanged += OnFlipChanged;

            _health.ApplyRemote(_hp.Value, _dead.Value);
            if (_sprite != null) _sprite.flipX = _flipX.Value;

            TeamManager.RegisterRemote(_team.Value, _member.Value, _movement);
        }

        public override void OnNetworkDespawn()
        {
            _hp.OnValueChanged -= OnHealthChanged;
            _dead.OnValueChanged -= OnDeadChanged;
            _flipX.OnValueChanged -= OnFlipChanged;
        }

        private void OnHealthChanged(int oldValue, int newValue) => _health.ApplyRemote(newValue, _dead.Value);
        private void OnDeadChanged(bool oldValue, bool newValue) => _health.ApplyRemote(_hp.Value, newValue);

        private void OnFlipChanged(bool oldValue, bool newValue)
        {
            if (_sprite != null) _sprite.flipX = newValue;
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (!IsServer)
            {
                _movement.SetMirrorGadget(_gadget.Value, _ropeAnchor.Value);
                return;
            }
            _hp.Value = _health.Hp;
            _dead.Value = _health.IsDead;
            if (_sprite != null) _flipX.Value = _sprite.flipX;
            _gadget.Value = (int)_movement.Gadget;
            if (_movement.Gadget == CharacterMovement.GadgetMode.Rope) _ropeAnchor.Value = _movement.RopeAnchor;
        }
    }
}
