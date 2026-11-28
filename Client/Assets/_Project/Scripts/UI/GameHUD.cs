using System.Collections.Generic;
using System.Text;
using Noryangjin.Character;
using Noryangjin.Core;
using Noryangjin.Network;
using Noryangjin.Weapon;
using UnityEngine;

namespace Noryangjin.UI
{
    public class GameHUD : MonoBehaviour
    {
        [SerializeField] private Color[] _teamColors =
        {
            new(0.65f, 0.95f, 0.45f),
            new(0.55f, 0.82f, 1f),
            new(1f, 0.75f, 0.4f),
            new(1f, 0.55f, 0.75f),
        };
        [Tooltip("체력 숫자 띄우는 높이 (발 기준, 칸)")]
        [SerializeField] private float _hpHeight = 3.4f;
        [SerializeField] private bool _showHelp = true;

        private struct Popup
        {
            public Vector3 World;
            public string Text;
            public Color Color;
            public float StartTime;
        }

        private readonly List<Popup> _popups = new();
        private GUIStyle _hpStyle, _bigStyle, _midStyle, _smallStyle;
        private int _styleHeight;

        private void OnEnable()
        {
            CharacterHealth.AnyDamaged += OnDamaged;
            CharacterHealth.AnyDied += OnDied;
        }

        private void OnDisable()
        {
            CharacterHealth.AnyDamaged -= OnDamaged;
            CharacterHealth.AnyDied -= OnDied;
        }

        private void OnDamaged(CharacterHealth h, int damage) =>
            _popups.Add(new Popup { World = h.Center + Vector2.up * 1.8f, Text = $"-{damage}", Color = new Color(1f, 0.35f, 0.3f), StartTime = Time.time });

        private void OnDied(CharacterHealth h, bool fell) =>
            _popups.Add(new Popup { World = h.Center + Vector2.up * 2.6f, Text = fell ? "추락!" : "사망", Color = new Color(0.85f, 0.85f, 0.85f), StartTime = Time.time });

        private Color TeamColor(int team) =>
            team >= 0 && team < _teamColors.Length ? _teamColors[team] : Color.white;

        private void BuildStyles()
        {
            if (_hpStyle != null && _styleHeight == Screen.height) return;
            _styleHeight = Screen.height;
            int u = Mathf.Max(10, Screen.height / 45);
            _hpStyle = new GUIStyle(GUI.skin.label) { fontSize = u, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _bigStyle = new GUIStyle(_hpStyle) { fontSize = u * 2 };
            _midStyle = new GUIStyle(_hpStyle) { fontSize = Mathf.RoundToInt(u * 1.3f), richText = true };
            _smallStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(u * 0.8f), alignment = TextAnchor.LowerLeft };
        }

        private void Update()
        {
            UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) NetSession.ReturnToMenu(null);
        }

        private void OnGUI()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            BuildStyles();

            DrawHealthLabels(cam);
            DrawPopups(cam);
            DrawTurnInfo();
            DrawWeaponBar();
            if (_showHelp) DrawHelp();
        }

        private void DrawHealthLabels(Camera cam)
        {
            foreach (CharacterHealth h in CharacterHealth.All)
            {
                if (h.IsDead) continue;
                Vector3 sp = cam.WorldToScreenPoint(h.transform.position + Vector3.up * _hpHeight);
                if (sp.z < 0f) continue;
                var r = new Rect(sp.x - 50f, Screen.height - sp.y - 15f, 100f, 30f);
                Shadowed(r, h.Hp.ToString(), _hpStyle, TeamColor(h.Team));
            }
        }

        private void DrawPopups(Camera cam)
        {
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                Popup p = _popups[i];
                float age = Time.time - p.StartTime;
                if (age > 1.2f) { _popups.RemoveAt(i); continue; }

                Vector3 sp = cam.WorldToScreenPoint(p.World + Vector3.up * age * 1.5f);
                Color c = p.Color;
                c.a = 1f - Mathf.Clamp01((age - 0.7f) / 0.5f);
                var r = new Rect(sp.x - 60f, Screen.height - sp.y - 18f, 120f, 36f);
                Shadowed(r, p.Text, _midStyle, c);
            }
        }

        private void DrawTurnInfo()
        {
            TurnManager turn = TurnManager.Instance;
            TeamManager teams = TeamManager.Instance;
            if (turn == null || teams == null) return;

            float w = Screen.width;
            if (turn.CurrentPhase == TurnManager.Phase.GameOver)
            {
                string title = turn.WinnerTeam >= 0 ? $"{teams.TeamName(turn.WinnerTeam)} 팀 승리!" : "무승부";
                Color c = turn.WinnerTeam >= 0 ? TeamColor(turn.WinnerTeam) : Color.white;
                Shadowed(new Rect(0, Screen.height * 0.35f, w, 80f), title, _bigStyle, c);
                int left = Mathf.CeilToInt(turn.ReturnCountdown);
                string region = Campaign.SelectedRegion >= 0 ? $"{Campaign.Regions[Campaign.SelectedRegion].Name} " : "";
                string sub = NetSession.IsClientOnly
                    ? $"{region}결과 저장! 곧 지도로 이동"
                    : $"{region}결과 저장! Enter: 지도로 ({left}초 뒤 자동)";
                Shadowed(new Rect(0, Screen.height * 0.35f + 80f, w, 40f), sub, _midStyle, Color.white);
                return;
            }

            if (turn.CurrentPhase == TurnManager.Phase.Waiting)
            {
                if (NetSession.IsNetworked)
                    Shadowed(new Rect(0, Screen.height * 0.4f, w, 50f), "상대 기다리는 중...", _bigStyle, Color.white);
                return;
            }

            int team = teams.ActiveTeam;
            string turnText = $"{teams.TeamName(team)} 팀 차례";
            if (NetSession.IsNetworked)
                turnText += team == NetSession.LocalTeam ? "  (내 차례!)" : "  (상대 차례)";
            Shadowed(new Rect(0, 8f, w, 40f), turnText, _midStyle, TeamColor(team));

            string timer;
            Color timerColor = Color.white;
            switch (turn.CurrentPhase)
            {
                case TurnManager.Phase.Action:
                    int sec = Mathf.CeilToInt(Mathf.Max(0f, turn.TimeLeft));
                    timer = sec.ToString();
                    if (sec <= 5) timerColor = new Color(1f, 0.4f, 0.35f);
                    break;
                case TurnManager.Phase.Retreat:
                    timer = $"후퇴! {Mathf.Max(0f, turn.TimeLeft):0.0}";
                    timerColor = new Color(1f, 0.85f, 0.4f);
                    break;
                default:
                    timer = "· · ·";
                    timerColor = new Color(0.8f, 0.8f, 0.8f);
                    break;
            }
            Shadowed(new Rect(0, 44f, w, 60f), timer, _bigStyle, timerColor);

            if (turn.MaxWind > 0f)
            {
                float wind = turn.Wind;
                int arrows = Mathf.CeilToInt(Mathf.Abs(wind) / turn.MaxWind * 3f);
                string arrowText = wind > 0f ? new string('▶', arrows) : new string('◀', arrows);
                string windText = wind > 0f ? $"바람 {wind:0.0} {arrowText}" : wind < 0f ? $"{arrowText} {-wind:0.0} 바람" : "바람 없음";
                Shadowed(new Rect(0, 104f, w, 36f), windText, _midStyle, new Color(0.75f, 0.9f, 1f));
            }
        }

        private void DrawWeaponBar()
        {
            TeamManager teams = TeamManager.Instance;
            CharacterMovement active = teams != null ? teams.Active : null;
            if (active == null || !active.gameObject.activeInHierarchy) return;
            var user = active.GetComponent<WeaponUser>();
            if (user == null || user.Weapons.Count == 0) return;

            bool canAttack = TurnManager.Instance == null || TurnManager.Instance.CanAttack;
            var sb = new StringBuilder();
            for (int i = 0; i < user.Weapons.Count; i++)
            {
                WeaponData wd = user.Weapons[i];
                if (wd == null) continue;
                if (i > 0) sb.Append("      ");
                string label = $"[{i + 1}] {wd.DisplayName}";
                sb.Append(i == user.CurrentIndex ? $"<color=#FFD640>▶ {label}</color>" : $"<color=#BBBBBB>{label}</color>");
            }

            float y = Screen.height - 70f;
            Shadowed(new Rect(0, y, Screen.width, 40f), sb.ToString(), _midStyle, canAttack ? Color.white : new Color(1f, 1f, 1f, 0.4f));

            if (user.IsCharging)
            {
                float bw = Screen.width * 0.3f, bh = 14f;
                var back = new Rect((Screen.width - bw) / 2f, y - 26f, bw, bh);
                GUI.color = new Color(0f, 0f, 0f, 0.6f);
                GUI.DrawTexture(back, Texture2D.whiteTexture);
                GUI.color = Color.Lerp(new Color(1f, 0.9f, 0.3f), new Color(1f, 0.3f, 0.2f), user.Power);
                GUI.DrawTexture(new Rect(back.x + 2f, back.y + 2f, (bw - 4f) * user.Power, bh - 4f), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
        }

        private void DrawHelp()
        {
            const string help = "A/D 이동 · Space 점프 · 마우스 조준 · 좌클릭 공격 (수류탄: 누르고 있다 놓기) · 1/2 무기 · Tab 캐릭터 변경 · F2 턴 넘기기 · Esc 메뉴";
            Shadowed(new Rect(10f, Screen.height - 28f, Screen.width - 20f, 24f), help, _smallStyle, new Color(1f, 1f, 1f, 0.8f));
        }

        private static void Shadowed(Rect r, string text, GUIStyle style, Color color)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, color.a * 0.8f);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), StripColorTags(text, style), style);
            GUI.color = color;
            GUI.Label(r, text, style);
            GUI.color = old;
        }

        private static string StripColorTags(string text, GUIStyle style)
        {
            if (!style.richText || !text.Contains("<color")) return text;
            return System.Text.RegularExpressions.Regex.Replace(text, "</?color[^>]*>", "");
        }
    }
}
