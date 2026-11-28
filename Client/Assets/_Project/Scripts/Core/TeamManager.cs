using System;
using System.Collections.Generic;
using Noryangjin.Character;
using Noryangjin.Network;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Noryangjin.Core
{
    public class TeamManager : MonoBehaviour
    {
        [Serializable]
        public class TeamConfig
        {
            public string Name = "Team";
            public GameObject Prefab;
            [Range(1, 5)] public int Count = 4;
        }

        public static TeamManager Instance { get; private set; }

        [SerializeField] private List<TeamConfig> _teams = new();
        [SerializeField] private SpawnManager _spawn;
        [SerializeField] private CameraFollow _cameraFollow;

        [Header("지금 캐릭 표시")]
        [SerializeField] private Sprite _markerSprite;
        [SerializeField] private float _markerHeight = 4.2f;

        [Header("테스트용 키")]
        [SerializeField] private bool _enableTestKeys = true;

        private static readonly List<(int team, int member, CharacterMovement movement)> _pendingRemote = new();

        private readonly List<List<CharacterMovement>> _members = new();
        private int[] _memberIndex = Array.Empty<int>();
        private int _team;
        private Transform _marker;
        private bool _started;

        public CharacterMovement Active { get; private set; }
        public int ActiveTeam => _team;
        public int TeamCount => _members.Count;
        public IReadOnlyList<CharacterMovement> GetMembers(int team) => _members[team];
        public string TeamName(int team) => team >= 0 && team < _teams.Count ? _teams[team].Name : "?";

        public event Action<CharacterMovement> ActiveChanged;

        private void Awake()
        {
            Instance = this;
            EnsureLists();
            foreach (var p in _pendingRemote) Register(p.team, p.member, p.movement);
            _pendingRemote.Clear();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            CreateMarker();
            if (!NetSession.IsNetworked) StartMatch();
        }

        public void StartMatch()
        {
            if (_started) return;
            _started = true;
            SpawnTeams();
            if (_members.Count > 0 && _members[0].Count > 0) SetActive(0, 0);
        }

        private void EnsureLists()
        {
            if (_members.Count == _teams.Count) return;
            _members.Clear();
            for (int t = 0; t < _teams.Count; t++) _members.Add(new List<CharacterMovement>());
            _memberIndex = new int[_teams.Count];
        }

        private void SpawnTeams()
        {
            EnsureLists();
            bool networked = NetSession.IsServer;

            int total = 0;
            foreach (TeamConfig t in _teams) if (t.Prefab != null) total += t.Count;

            List<Vector2> positions = _spawn != null ? _spawn.ComputePositions(total) : new List<Vector2>();
            int p = 0;

            for (int teamIndex = 0; teamIndex < _teams.Count; teamIndex++)
            {
                TeamConfig t = _teams[teamIndex];
                List<CharacterMovement> list = _members[teamIndex];
                list.Clear();
                if (t.Prefab == null) continue;

                for (int i = 0; i < t.Count; i++)
                {
                    Vector2 pos = p < positions.Count ? positions[p] : new Vector2(5 + p * 3, 30);
                    p++;
                    GameObject go = Instantiate(t.Prefab, pos, Quaternion.identity);
                    go.name = $"{t.Name} {i + 1}";
                    var move = go.GetComponent<CharacterMovement>();
                    move.AcceptInput = false;
                    var health = go.GetComponent<CharacterHealth>();
                    if (health != null) health.Team = teamIndex;
                    list.Add(move);

                    if (networked)
                    {
                        move.UseRemoteInput = teamIndex != NetSession.LocalTeam;
                        var netChar = go.GetComponent<NetCharacter>();
                        if (netChar != null) netChar.SetIdentity(teamIndex, i);
                        var no = go.GetComponent<NetworkObject>();
                        if (no != null) no.Spawn(true);
                    }
                }
            }
        }

        public static void RegisterRemote(int team, int member, CharacterMovement movement)
        {
            if (Instance != null) Instance.Register(team, member, movement);
            else _pendingRemote.Add((team, member, movement));
        }

        private void Register(int team, int member, CharacterMovement movement)
        {
            EnsureLists();
            if (team < 0 || team >= _members.Count || movement == null) return;
            List<CharacterMovement> list = _members[team];
            while (list.Count <= member) list.Add(null);
            list[member] = movement;
            movement.name = $"{TeamName(team)} {member + 1}";
            var health = movement.GetComponent<CharacterHealth>();
            if (health != null) health.Team = team;
        }

        public void SetActiveRemote(CharacterMovement movement)
        {
            if (movement == null || movement == Active) return;
            Active = movement;
            var health = movement.GetComponent<CharacterHealth>();
            _team = health != null ? health.Team : _team;
            if (_cameraFollow != null) _cameraFollow.Target = Active.transform;
            ActiveChanged?.Invoke(Active);
        }

        public bool IsLocallyControlled(CharacterMovement movement)
        {
            if (movement == null) return false;
            if (!NetSession.IsNetworked) return true;
            var health = movement.GetComponent<CharacterHealth>();
            return health != null && health.Team == NetSession.LocalTeam;
        }

        private void Update()
        {
            if (!_enableTestKeys) return;
            Keyboard kb = Keyboard.current;
            if (kb == null || Active == null || !IsLocallyControlled(Active)) return;

            if (kb.tabKey.wasPressedThisFrame)
            {
                if (NetSession.IsClientOnly) { if (MatchNet.Instance != null) MatchNet.Instance.RequestNextCharacter(); }
                else if (TurnManager.Instance == null || TurnManager.Instance.CanSwitchCharacter) NextCharacter();
            }

            if (kb.f2Key.wasPressedThisFrame)
            {
                if (NetSession.IsClientOnly) { if (MatchNet.Instance != null) MatchNet.Instance.RequestEndTurn(); }
                else if (TurnManager.Instance != null) TurnManager.Instance.EndTurnNow();
                else NextTeam();
            }
        }

        private void LateUpdate()
        {
            if (_marker == null) return;
            bool show = Active != null && Active.gameObject.activeInHierarchy &&
                        (TurnManager.Instance == null || TurnManager.Instance.CanMove);
            _marker.gameObject.SetActive(show);
            if (!show) return;
            float bob = Mathf.Sin(Time.time * 6f) * 0.15f;
            _marker.position = Active.transform.position + new Vector3(0f, _markerHeight + bob, 0f);
        }

        public void NextCharacter()
        {
            List<CharacterMovement> list = _members[_team];
            for (int step = 1; step <= list.Count; step++)
            {
                int i = (_memberIndex[_team] + step) % list.Count;
                if (IsAlive(list[i])) { SetActive(_team, i); return; }
            }
        }

        public void NextTeam()
        {
            for (int step = 1; step <= _members.Count; step++)
            {
                int t = (_team + step) % _members.Count;
                List<CharacterMovement> list = _members[t];
                for (int k = 1; k <= list.Count; k++)
                {
                    int i = (_memberIndex[t] + k) % list.Count;
                    if (IsAlive(list[i])) { SetActive(t, i); return; }
                }
            }
        }

        public int AliveTeamCount(out int lastAliveTeam)
        {
            int count = 0;
            lastAliveTeam = -1;
            for (int t = 0; t < _members.Count; t++)
            {
                foreach (CharacterMovement m in _members[t])
                {
                    if (!IsAlive(m)) continue;
                    count++;
                    lastAliveTeam = t;
                    break;
                }
            }
            return count;
        }

        private void SetActive(int team, int index)
        {
            foreach (List<CharacterMovement> list in _members)
                foreach (CharacterMovement m in list)
                    if (m != null) m.AcceptInput = false;

            _team = team;
            _memberIndex[team] = index;
            Active = _members[team][index];
            Active.AcceptInput = true;
            if (_cameraFollow != null) _cameraFollow.Target = Active.transform;
            ActiveChanged?.Invoke(Active);
        }

        public static bool IsAlive(CharacterMovement m)
        {
            if (m == null || !m.gameObject.activeInHierarchy) return false;
            var h = m.GetComponent<CharacterHealth>();
            return h == null || !h.IsDead;
        }

        private void CreateMarker()
        {
            if (_markerSprite == null) return;
            var go = new GameObject("ActiveMarker");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _markerSprite;
            sr.sortingOrder = 50;
            _marker = go.transform;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _pendingRemote.Clear();
    }
}
