using System;
using Noryangjin.Character;
using Noryangjin.Weapon;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Noryangjin.Core
{
    public class TurnManager : MonoBehaviour
    {
        public enum Phase { Waiting, Action, Retreat, Settling, GameOver }

        public static TurnManager Instance { get; private set; }

        [Tooltip("한 턴 시간 (초)")]
        [SerializeField, Range(5f, 30f)] private float _turnTime = 15f;
        [Tooltip("공격하고 도망갈 수 있는 시간 (초)")]
        [SerializeField] private float _retreatTime = 3f;
        [Tooltip("다 멈출 때까지 기다리는 시간 최소/최대 (초)")]
        [SerializeField] private float _minSettleTime = 0.6f;
        [SerializeField] private float _maxSettleTime = 6f;

        public Phase CurrentPhase { get; private set; } = Phase.Waiting;
        public float TimeLeft { get; private set; }
        public float TurnTime => _turnTime;
        public int TurnNumber { get; private set; }
        public int WinnerTeam { get; private set; } = -1;

        public bool CanAttack => CurrentPhase == Phase.Action;
        public bool CanMove => CurrentPhase == Phase.Action || CurrentPhase == Phase.Retreat;
        public bool CanSwitchCharacter => CurrentPhase == Phase.Action;

        public event Action TurnStarted;
        public event Action<int> GameEnded;

        private float _settleTimer;

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            TeamManager teams = TeamManager.Instance;
            if (teams == null) return;

            switch (CurrentPhase)
            {
                case Phase.Waiting:
                    if (teams.Active != null) StartTurn();
                    break;

                case Phase.Action:
                case Phase.Retreat:
                    TimeLeft -= Time.deltaTime;
                    if (TimeLeft <= 0f || ActiveIsDead()) BeginSettle();
                    break;

                case Phase.Settling:
                    _settleTimer += Time.deltaTime;
                    if ((_settleTimer >= _minSettleTime && AllSettled()) || _settleTimer >= _maxSettleTime)
                        EndTurn();
                    break;

                case Phase.GameOver:
                    Keyboard kb = Keyboard.current;
                    if (kb != null && kb.rKey.wasPressedThisFrame) Restart();
                    break;
            }
        }

        public void Restart()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0)
            {
                SceneManager.LoadScene(scene.buildIndex);
                return;
            }
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Debug.LogWarning("[TurnManager] 씬이 Build Profiles에 없어 다시 시작할 수 없습니다.");
#endif
        }

        private void StartTurn()
        {
            TurnNumber++;
            CurrentPhase = Phase.Action;
            TimeLeft = _turnTime;
            ApplyControl();
            TurnStarted?.Invoke();
        }

        public void NotifyAttacked()
        {
            if (CurrentPhase != Phase.Action) return;
            CurrentPhase = Phase.Retreat;
            TimeLeft = _retreatTime;
            ApplyControl();
        }

        public void EndTurnNow()
        {
            if (CurrentPhase == Phase.Action || CurrentPhase == Phase.Retreat) BeginSettle();
        }

        private void BeginSettle()
        {
            CurrentPhase = Phase.Settling;
            _settleTimer = 0f;
            ApplyControl();
        }

        private void EndTurn()
        {
            TeamManager teams = TeamManager.Instance;
            int alive = teams.AliveTeamCount(out int lastAlive);
            if (alive <= 1)
            {
                CurrentPhase = Phase.GameOver;
                WinnerTeam = alive == 1 ? lastAlive : -1;
                ApplyControl();
                Debug.Log($"[TurnManager] 게임 종료 — {(WinnerTeam >= 0 ? teams.TeamName(WinnerTeam) + " 승리" : "무승부")}");
                GameEnded?.Invoke(WinnerTeam);
                return;
            }

            teams.NextTeam();
            StartTurn();
        }

        private void ApplyControl()
        {
            CharacterMovement active = TeamManager.Instance != null ? TeamManager.Instance.Active : null;
            if (active == null) return;
            active.AcceptInput = CanMove && !ActiveIsDead();
        }

        private bool ActiveIsDead()
        {
            CharacterMovement active = TeamManager.Instance.Active;
            if (active == null || !active.gameObject.activeInHierarchy) return true;
            var h = active.GetComponent<CharacterHealth>();
            return h != null && h.IsDead;
        }

        private static bool AllSettled()
        {
            if (GrenadeProjectile.ActiveCount > 0) return false;
            foreach (CharacterHealth h in CharacterHealth.All)
                if (!h.Movement.IsSettled) return false;
            return true;
        }
    }
}
