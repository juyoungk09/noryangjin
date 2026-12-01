using System;
using Noryangjin.Character;
using Noryangjin.Core;
using Noryangjin.Terrain;
using Noryangjin.Weapon;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Noryangjin.Network
{
    public class MatchNet : NetworkBehaviour, IFxReplicator
    {
        public static MatchNet Instance { get; private set; }

        private readonly NetworkVariable<bool> _started = new(false);
        private readonly NetworkVariable<int> _phase = new(0);
        private readonly NetworkVariable<float> _timeLeft = new(0f);
        private readonly NetworkVariable<float> _wind = new(0f);
        private readonly NetworkVariable<int> _turnNumber = new(0);
        private readonly NetworkVariable<int> _winner = new(-1);
        private readonly NetworkVariable<ulong> _activeId = new(ulong.MaxValue);
        private readonly NetworkVariable<int> _region = new(-1);
        private readonly NetworkVariable<int> _gadgetUses = new(0);

        private bool _clientReady;
        private CharacterMovement _serverLastActive;

        private InputAction _moveAction;
        private InputAction _jumpAction;
        private float _sentMove;
        private float _sentClimb;
        private int _sentFacing;

        public bool Started => _started.Value;

        private void Awake() => Instance = this;

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _region.Value = Campaign.SelectedRegion;
                Fx.Replicator = this;
                GrenadeProjectile.Thrown += OnGrenadeThrown;
                BrickProjectile.Thrown += OnBrickThrown;
                FieldItems.Spawned += OnItemSpawned;
                FieldItems.Removed += OnItemRemoved;
                FieldItems.Triggered += OnItemTriggered;
                CharacterHealth.AnyDied += OnCharacterDied;
                if (TerrainManager.Instance != null)
                {
                    TerrainManager.Instance.Exploded += OnTerrainExploded;
                    TerrainManager.Instance.Dug += OnTerrainDug;
                }
                return;
            }

            _moveAction = InputSystem.actions.FindAction("Player/Move", true);
            _jumpAction = InputSystem.actions.FindAction("Player/Jump", true);
            Campaign.SelectedRegion = _region.Value;
            if (StageRuntime.Instance != null) StageRuntime.Instance.Build(_region.Value);
            ClientReadyRpc();
        }

        public override void OnNetworkDespawn()
        {
            if (!IsServer) return;
            if (ReferenceEquals(Fx.Replicator, this)) Fx.Replicator = null;
            GrenadeProjectile.Thrown -= OnGrenadeThrown;
            BrickProjectile.Thrown -= OnBrickThrown;
            FieldItems.Spawned -= OnItemSpawned;
            FieldItems.Removed -= OnItemRemoved;
            FieldItems.Triggered -= OnItemTriggered;
            CharacterHealth.AnyDied -= OnCharacterDied;
            if (TerrainManager.Instance != null)
            {
                TerrainManager.Instance.Exploded -= OnTerrainExploded;
                TerrainManager.Instance.Dug -= OnTerrainDug;
            }
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsServer) ServerUpdate();
            else ClientUpdate();
        }

        private void ServerUpdate()
        {
            TurnManager turn = TurnManager.Instance;
            TeamManager teams = TeamManager.Instance;
            if (turn == null || teams == null) return;

            _phase.Value = (int)turn.CurrentPhase;
            _timeLeft.Value = turn.TimeLeft;
            _wind.Value = turn.Wind;
            _turnNumber.Value = turn.TurnNumber;
            _winner.Value = turn.WinnerTeam;
            _gadgetUses.Value = GadgetUses.Pack();

            CharacterMovement active = teams.Active;
            if (active != _serverLastActive)
            {
                if (_serverLastActive != null) _serverLastActive.ClearRemoteInput();
                _serverLastActive = active;
            }
            var no = active != null ? active.GetComponent<NetworkObject>() : null;
            _activeId.Value = no != null && no.IsSpawned ? no.NetworkObjectId : ulong.MaxValue;
        }

        private void ClientUpdate()
        {
            TurnManager turn = TurnManager.Instance;
            TeamManager teams = TeamManager.Instance;
            if (turn == null || teams == null) return;

            turn.ApplyRemoteState(_phase.Value, _timeLeft.Value, _wind.Value, _turnNumber.Value, _winner.Value);
            GadgetUses.Unpack(_gadgetUses.Value);

            CharacterMovement active = FindMovement(_activeId.Value);
            if (active != null) teams.SetActiveRemote(active);

            SendLocalInput(teams, turn);
        }

        private void SendLocalInput(TeamManager teams, TurnManager turn)
        {
            CharacterMovement active = teams.Active;
            bool mine = active != null && teams.IsLocallyControlled(active) && turn.CanMove;

            float move = mine ? Mathf.Round(_moveAction.ReadValue<Vector2>().x * 10f) / 10f : 0f;
            if (!Mathf.Approximately(move, _sentMove))
            {
                _sentMove = move;
                MoveRpc(move);
            }
            if (mine && _jumpAction.WasPressedThisFrame()) JumpRpc();

            float climb = mine ? Mathf.Round(_moveAction.ReadValue<Vector2>().y) : 0f;
            if (!Mathf.Approximately(climb, _sentClimb))
            {
                _sentClimb = climb;
                ClimbRpc(climb);
            }
            Keyboard kb = Keyboard.current;
            if (mine && kb != null && kb.qKey.wasPressedThisFrame) ReleaseRpc();

            if (mine && turn.CanAttack)
            {
                var user = active.GetComponent<WeaponUser>();
                int facing = user != null && user.AimDir.x < 0f ? -1 : 1;
                if (facing != _sentFacing)
                {
                    _sentFacing = facing;
                    FacingRpc(facing);
                }
            }
        }

        private static CharacterMovement FindMovement(ulong networkObjectId)
        {
            if (networkObjectId == ulong.MaxValue || NetworkManager.Singleton == null) return null;
            return NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out NetworkObject no)
                ? no.GetComponent<CharacterMovement>()
                : null;
        }

        public void RequestFire(int weaponIndex, Vector2 aim, float power) => FireRpc(weaponIndex, aim, power);
        public void RequestSelect(int weaponIndex) => SelectRpc(weaponIndex);
        public void RequestNextCharacter() => NextCharacterRpc();
        public void RequestEndTurn() => EndTurnRpc();

        private static CharacterMovement RemoteTurnCharacter(RpcParams rpcParams)
        {
            if (rpcParams.Receive.SenderClientId == NetworkManager.ServerClientId) return null;
            TeamManager teams = TeamManager.Instance;
            if (teams == null || teams.Active == null) return null;
            var health = teams.Active.GetComponent<CharacterHealth>();
            return health != null && health.Team == 1 ? teams.Active : null;
        }

        [Rpc(SendTo.Server)]
        private void ClientReadyRpc()
        {
            if (_clientReady) return;
            _clientReady = true;
            if (TeamManager.Instance != null) TeamManager.Instance.StartMatch();
            _started.Value = true;
        }

        [Rpc(SendTo.Server)]
        private void MoveRpc(float move, RpcParams rpcParams = default)
        {
            CharacterMovement c = RemoteTurnCharacter(rpcParams);
            if (c != null) c.SetRemoteMove(move);
        }

        [Rpc(SendTo.Server)]
        private void JumpRpc(RpcParams rpcParams = default)
        {
            CharacterMovement c = RemoteTurnCharacter(rpcParams);
            if (c != null) c.RemoteJump();
        }

        [Rpc(SendTo.Server)]
        private void ClimbRpc(float climb, RpcParams rpcParams = default)
        {
            CharacterMovement c = RemoteTurnCharacter(rpcParams);
            if (c != null) c.SetRemoteClimb(climb);
        }

        [Rpc(SendTo.Server)]
        private void ReleaseRpc(RpcParams rpcParams = default)
        {
            CharacterMovement c = RemoteTurnCharacter(rpcParams);
            if (c != null) c.RemoteRelease();
        }

        [Rpc(SendTo.Server)]
        private void FacingRpc(int facing, RpcParams rpcParams = default)
        {
            CharacterMovement c = RemoteTurnCharacter(rpcParams);
            if (c != null && c.IsSettled) c.SetFacing(facing);
        }

        [Rpc(SendTo.Server)]
        private void SelectRpc(int weaponIndex, RpcParams rpcParams = default)
        {
            CharacterMovement c = RemoteTurnCharacter(rpcParams);
            var user = c != null ? c.GetComponent<WeaponUser>() : null;
            if (user != null) user.Select(weaponIndex);
        }

        [Rpc(SendTo.Server)]
        private void FireRpc(int weaponIndex, Vector2 aim, float power, RpcParams rpcParams = default)
        {
            CharacterMovement c = RemoteTurnCharacter(rpcParams);
            var user = c != null ? c.GetComponent<WeaponUser>() : null;
            if (user != null) user.FireFromNetwork(weaponIndex, aim, Mathf.Clamp01(power));
        }

        [Rpc(SendTo.Server)]
        private void NextCharacterRpc(RpcParams rpcParams = default)
        {
            if (RemoteTurnCharacter(rpcParams) == null) return;
            if (TurnManager.Instance != null && TurnManager.Instance.CanSwitchCharacter) TeamManager.Instance.NextCharacter();
        }

        [Rpc(SendTo.Server)]
        private void EndTurnRpc(RpcParams rpcParams = default)
        {
            if (RemoteTurnCharacter(rpcParams) == null) return;
            if (TurnManager.Instance != null) TurnManager.Instance.EndTurnNow();
        }

        private void OnTerrainExploded(Vector2 pos, float radius, int removed) => ExplodeTerrainRpc(pos, radius);

        private void OnTerrainDug(Vector2 from, Vector2 to, float radius, int removed) => DigTerrainRpc(from, to, radius);

        [Rpc(SendTo.NotServer)]
        private void DigTerrainRpc(Vector2 from, Vector2 to, float radius)
        {
            if (TerrainManager.Instance != null) TerrainManager.Instance.DigLine(from, to, radius);
        }

        [Rpc(SendTo.NotServer)]
        private void ExplodeTerrainRpc(Vector2 pos, float radius)
        {
            if (TerrainManager.Instance != null) TerrainManager.Instance.Explode(pos, radius);
        }

        private void OnGrenadeThrown(GrenadeWeapon data, Vector2 pos, Vector2 velocity, float wind, Collider2D thrower)
        {
            var user = thrower != null ? thrower.GetComponent<WeaponUser>() : null;
            var no = thrower != null ? thrower.GetComponent<NetworkObject>() : null;
            if (user == null || no == null) return;
            int index = -1;
            for (int i = 0; i < user.Weapons.Count; i++)
                if (user.Weapons[i] == data) { index = i; break; }
            if (index >= 0) GrenadeRpc(no.NetworkObjectId, index, pos, velocity, wind);
        }

        [Rpc(SendTo.NotServer)]
        private void GrenadeRpc(ulong throwerId, int weaponIndex, Vector2 pos, Vector2 velocity, float wind)
        {
            CharacterMovement thrower = FindMovement(throwerId);
            var user = thrower != null ? thrower.GetComponent<WeaponUser>() : null;
            if (user == null || weaponIndex < 0 || weaponIndex >= user.Weapons.Count) return;
            if (user.Weapons[weaponIndex] is GrenadeWeapon data)
                GrenadeProjectile.SpawnVisual(data, pos, velocity, wind, user.Collider);
        }

        private void OnBrickThrown(BrickWeapon data, Vector2 pos, Vector2 velocity, float wind, Collider2D thrower)
        {
            var user = thrower != null ? thrower.GetComponent<WeaponUser>() : null;
            var no = thrower != null ? thrower.GetComponent<NetworkObject>() : null;
            if (user == null || no == null) return;
            for (int i = 0; i < user.Weapons.Count; i++)
                if (user.Weapons[i] == data) { BrickRpc(no.NetworkObjectId, i, pos, velocity, wind); return; }
        }

        [Rpc(SendTo.NotServer)]
        private void BrickRpc(ulong throwerId, int weaponIndex, Vector2 pos, Vector2 velocity, float wind)
        {
            CharacterMovement thrower = FindMovement(throwerId);
            var user = thrower != null ? thrower.GetComponent<WeaponUser>() : null;
            if (user == null || weaponIndex < 0 || weaponIndex >= user.Weapons.Count) return;
            if (user.Weapons[weaponIndex] is BrickWeapon data)
                BrickProjectile.SpawnVisual(data, pos, velocity, wind, user.Collider);
        }

        private void OnItemSpawned(FieldItem item) => ItemSpawnRpc(item.Id, (int)item.Kind, item.Position);
        private void OnItemRemoved(int id) => ItemRemoveRpc(id);
        private void OnItemTriggered(int id) => ItemTriggerRpc(id);

        [Rpc(SendTo.NotServer)]
        private void ItemSpawnRpc(int id, int kind, Vector2 pos)
        {
            if (FieldItems.Instance != null) FieldItems.Instance.SpawnVisual((FieldItemKind)kind, id, pos);
        }

        [Rpc(SendTo.NotServer)]
        private void ItemRemoveRpc(int id)
        {
            if (FieldItems.Instance != null) FieldItems.Instance.RemoveVisual(id);
        }

        [Rpc(SendTo.NotServer)]
        private void ItemTriggerRpc(int id)
        {
            if (FieldItems.Instance != null) FieldItems.Instance.TriggerVisual(id);
        }

        private void OnCharacterDied(CharacterHealth health, bool fell)
        {
            if (!fell) return;
            var no = health.GetComponent<NetworkObject>();
            if (no != null && no.IsSpawned) CharacterFellRpc(no.NetworkObjectId);
        }

        [Rpc(SendTo.NotServer)]
        private void CharacterFellRpc(ulong networkObjectId)
        {
            CharacterMovement c = FindMovement(networkObjectId);
            var health = c != null ? c.GetComponent<CharacterHealth>() : null;
            if (health != null) health.ApplyFell();
        }

        public void Line(Vector2 from, Vector2 to, Color color, float thickness, float duration) =>
            FxLineRpc(from, to, color, thickness, duration);

        public void Burst(Vector2 pos, int count, float speed, Color a, Color b) =>
            FxBurstRpc(pos, count, speed, a, b);

        [Rpc(SendTo.NotServer)]
        private void FxLineRpc(Vector2 from, Vector2 to, Color color, float thickness, float duration) =>
            Fx.LineLocal(from, to, color, thickness, duration);

        [Rpc(SendTo.NotServer)]
        private void FxBurstRpc(Vector2 pos, int count, float speed, Color a, Color b) =>
            Fx.BurstLocal(pos, count, speed, a, b);
    }
}
