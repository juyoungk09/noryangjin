using System.Collections.Generic;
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
        private GUIStyle _hpStyle, _bigStyle, _midStyle, _smallStyle, _keyStyle, _countStyle;
        private int _styleHeight;

        private void OnEnable()
        {
            CharacterHealth.AnyDamaged += OnDamaged;
            CharacterHealth.AnyDied += OnDied;
            CharacterHealth.AnyHealed += OnHealed;
        }

        private void OnDisable()
        {
            CharacterHealth.AnyDamaged -= OnDamaged;
            CharacterHealth.AnyDied -= OnDied;
            CharacterHealth.AnyHealed -= OnHealed;
        }

        private void OnDamaged(CharacterHealth h, int damage) =>
            _popups.Add(new Popup { World = h.Center + Vector2.up * 1.8f, Text = $"-{damage}", Color = new Color(1f, 0.35f, 0.3f), StartTime = Time.time });

        private void OnHealed(CharacterHealth h, int amount) =>
            _popups.Add(new Popup { World = h.Center + Vector2.up * 1.8f, Text = $"+{amount}", Color = new Color(0.45f, 1f, 0.45f), StartTime = Time.time });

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
            _keyStyle = new GUIStyle(_smallStyle) { fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft };
            _countStyle = new GUIStyle(_keyStyle) { alignment = TextAnchor.LowerRight };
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
            float alpha = canAttack ? 1f : 0.45f;
            float slot = Mathf.Round(Screen.height * 0.075f);
            float gap = slot * 0.18f;
            int count = user.Weapons.Count;
            float totalW = count * slot + (count - 1) * gap;
            float x0 = (Screen.width - totalW) / 2f;
            float y = Screen.height - slot - 62f;
            var gold = new Color(1f, 0.84f, 0.25f, alpha);

            for (int i = 0; i < count; i++)
            {
                WeaponData wd = user.Weapons[i];
                if (wd == null) continue;
                bool selected = i == user.CurrentIndex;
                var box = new Rect(x0 + i * (slot + gap), y, slot, slot);

                GUI.color = selected ? gold : new Color(0.35f, 0.37f, 0.45f, alpha);
                GUI.DrawTexture(box, Texture2D.whiteTexture);
                float border = selected ? 3f : 2f;
                GUI.color = new Color(0.1f, 0.11f, 0.17f, 0.9f * alpha);
                GUI.DrawTexture(new Rect(box.x + border, box.y + border, box.width - border * 2f, box.height - border * 2f), Texture2D.whiteTexture);

                GUI.color = new Color(1f, 1f, 1f, alpha);
                if (wd.Icon != null) DrawSprite(wd.Icon, new Rect(box.x + slot * 0.2f, box.y + slot * 0.2f, slot * 0.6f, slot * 0.6f));
                GUI.color = Color.white;

                Shadowed(new Rect(box.x + 5f, box.y + 2f, slot, _keyStyle.fontSize + 6f), (i + 1).ToString(), _keyStyle, selected ? gold : new Color(0.8f, 0.8f, 0.8f, alpha));
                int left = user.UsesLeft(i);
                if (left >= 0)
                {
                    if (left == 0)
                    {
                        GUI.color = new Color(0f, 0f, 0f, 0.55f);
                        GUI.DrawTexture(box, Texture2D.whiteTexture);
                        GUI.color = Color.white;
                    }
                    Shadowed(new Rect(box.x, box.yMax - _keyStyle.fontSize - 8f, box.width - 5f, _keyStyle.fontSize + 6f), $"×{left}", _countStyle,
                        left > 0 ? new Color(0.75f, 1f, 0.75f, alpha) : new Color(1f, 0.5f, 0.45f, alpha));
                }

                if (selected || wd.Icon == null)
                    Shadowed(new Rect(box.center.x - 80f, box.yMax + 2f, 160f, 22f), wd.DisplayName, _hpStyle, selected ? gold : new Color(0.8f, 0.8f, 0.8f, alpha));
            }

            string hint = active.Gadget switch
            {
                CharacterMovement.GadgetMode.Rope => "W/S 로프 줄이기·늘리기 · A/D 흔들기 · Q 또는 Space 끊기",
                CharacterMovement.GadgetMode.Pogo => "A/D 방향 · 공중에서 Space = 다음엔 높이 뛰기 · Q 내리기",
                _ => null,
            };
            if (hint != null)
                Shadowed(new Rect(0, y - 58f, Screen.width, 26f), hint, _hpStyle, new Color(0.85f, 0.95f, 1f));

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
            const string help = "A/D 이동 · Space 점프 · 마우스 조준 · 좌클릭 공격 (수류탄: 누르고 있다 놓기) · 1~4 무기 · Q 로프/콩콩이 해제 · Tab 캐릭터 변경 · F2 턴 넘기기 · Esc 메뉴";
            Shadowed(new Rect(10f, Screen.height - 28f, Screen.width - 20f, 24f), help, _smallStyle, new Color(1f, 1f, 1f, 0.8f));
        }

        private static void DrawSprite(Sprite sprite, Rect area)
        {
            Rect tr = sprite.textureRect;
            Texture2D tex = sprite.texture;
            float scale = Mathf.Min(area.width / tr.width, area.height / tr.height);
            float w = tr.width * scale, h = tr.height * scale;
            var dst = new Rect(area.x + (area.width - w) / 2f, area.y + (area.height - h) / 2f, w, h);
            var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
            GUI.DrawTextureWithTexCoords(dst, tex, uv);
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
