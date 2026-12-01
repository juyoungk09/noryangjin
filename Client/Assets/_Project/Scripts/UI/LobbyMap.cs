using Noryangjin.Core;
using Noryangjin.Network;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Noryangjin.UI
{
    public class LobbyMap : NetworkBehaviour
    {
        [SerializeField] private Texture2D _map;
        [SerializeField] private Color _letterbox = new Color32(203, 219, 252, 255);

        private static readonly Color Open = new Color32(120, 246, 0, 255);
        private static readonly Color SoldierWin = new Color32(225, 55, 50, 255);
        private static readonly Color CitizenWin = new Color32(50, 110, 235, 255);
        private static readonly Color Locked = new Color32(130, 130, 130, 255);

        private readonly NetworkVariable<int> _results = new(0);
        private readonly NetworkVariable<int> _storyScene = new(-1);
        private readonly NetworkVariable<int> _storyLine = new(0);

        private StoryPlayer _story;

        private GUIStyle _label, _info, _big, _button;
        private int _styleHeight;
        private int _hover = -1;

        private bool CanChoose => !NetSession.IsNetworked || IsServer;
        private bool StoryPlaying => _story != null && _story.IsPlaying;

        private void Awake() => _story = GetComponent<StoryPlayer>();

        private void Start()
        {
            if (CanChoose) PlayAutoStory();
        }

        private readonly System.Collections.Generic.Queue<string> _storyQueue = new();

        private void PlayAutoStory()
        {
            if (_story == null) return;
            _storyQueue.Clear();

            if (!Campaign.IntroShown)
            {
                _storyQueue.Enqueue("intro");
                Campaign.IntroShown = true;
            }

            if (Campaign.PendingRegion >= 0 && Campaign.PendingTeam >= 0)
            {
                _storyQueue.Enqueue($"{Campaign.Regions[Campaign.PendingRegion].Id}_after_{Campaign.TeamIds[Campaign.PendingTeam]}");
                Campaign.ClearPendingResult();
            }

            if (Campaign.AllNonFinalDone && !Campaign.UnlockShown && Campaign.FinalWinner < 0)
            {
                _storyQueue.Enqueue("noryangjin_unlock");
                Campaign.UnlockShown = true;
            }

            int final = Campaign.FinalWinner;
            if (final >= 0 && !Campaign.EndingShown)
            {
                _storyQueue.Enqueue("ending_" + Campaign.TeamIds[final]);
                _storyQueue.Enqueue("outro");
                Campaign.EndingShown = true;
            }

            PlayNextInQueue();
        }

        private void PlayNextInQueue()
        {
            while (_storyQueue.Count > 0)
            {
                string id = _storyQueue.Dequeue();
                if (_story.Play(id, PlayNextInQueue)) return;
            }
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) _results.Value = Campaign.Pack();
            else
            {
                Campaign.Unpack(_results.Value);
                _results.OnValueChanged += OnResultsChanged;
            }
        }

        public override void OnNetworkDespawn() => _results.OnValueChanged -= OnResultsChanged;

        private static void OnResultsChanged(int oldValue, int newValue) => Campaign.Unpack(newValue);

        private void Update()
        {
            if (IsSpawned && IsServer)
            {
                _results.Value = Campaign.Pack();
                if (_story != null)
                {
                    _storyScene.Value = _story.IsPlaying ? _story.SceneIndex : -1;
                    _storyLine.Value = _story.LineIndex;
                }
            }
            else if (IsSpawned && _story != null)
            {
                _story.Interactive = false;
                _story.SetState(_storyScene.Value, _storyLine.Value);
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) NetSession.ReturnToMenu(null);
        }

        private void StartRegion(int region)
        {
            if (!CanChoose || StoryPlaying || !Campaign.IsPlayable(region)) return;
            string before = Campaign.Regions[region].Id + "_before";
            if (_story != null && _story.Has(before)) _story.Play(before, () => LoadRegion(region));
            else LoadRegion(region);
        }

        private void LoadRegion(int region)
        {
            Campaign.SelectedRegion = region;
            if (NetSession.IsNetworked)
                NetworkManager.Singleton.SceneManager.LoadScene(NetSession.GameScene, LoadSceneMode.Single);
            else
                SceneManager.LoadScene(NetSession.GameScene);
        }

        private void NewCampaign()
        {
            if (!CanChoose || StoryPlaying) return;
            Campaign.Reset();
            PlayAutoStory();
        }

        private void BuildStyles()
        {
            if (_label != null && _styleHeight == Screen.height) return;
            _styleHeight = Screen.height;
            int u = Mathf.Max(11, Screen.height / 40);
            _label = new GUIStyle(GUI.skin.label) { fontSize = u, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _info = new GUIStyle(GUI.skin.label) { fontSize = u, alignment = TextAnchor.UpperLeft, wordWrap = true, richText = true };
            _big = new GUIStyle(GUI.skin.label) { fontSize = u * 2, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _button = new GUIStyle(GUI.skin.button) { fontSize = u, fontStyle = FontStyle.Bold };
        }

        private void OnGUI()
        {
            BuildStyles();
            float sw = Screen.width, sh = Screen.height;

            GUI.color = _letterbox;
            GUI.DrawTexture(new Rect(0, 0, sw, sh), Texture2D.whiteTexture);
            GUI.color = Color.white;

            Rect mapRect = FitRect(sw, sh);
            if (_map != null) GUI.DrawTexture(mapRect, _map, ScaleMode.StretchToFill);
            float px = mapRect.width / (_map != null ? _map.width : 240f);

            Vector2 mouse = Event.current.mousePosition;
            _hover = -1;
            for (int i = 0; i < Campaign.Regions.Length; i++)
            {
                Campaign.Region r = Campaign.Regions[i];
                Vector2 c = new Vector2(mapRect.x + (r.MapPixel.x + 0.5f) * px, mapRect.y + (r.MapPixel.y + 0.5f) * px);
                float size = (r.IsFinal ? 6f : 5f) * px;
                var hit = new Rect(c.x - size, c.y - size, size * 2f, size * 2f);
                if (hit.Contains(mouse)) _hover = i;
                DrawMarker(i, c, size);

                var labelRect = new Rect(c.x + size * 0.8f, c.y - size, 200f, size * 2f);
                Shadow(labelRect, r.Name, _label, MarkerColor(i));

                if (!StoryPlaying && Event.current.type == EventType.MouseDown && Event.current.button == 0 && hit.Contains(mouse))
                {
                    StartRegion(i);
                    Event.current.Use();
                }
            }

            if (StoryPlaying) return;
            DrawInfoPanel(sw, sh);
            DrawFinal(sw, sh);
        }

        private Rect FitRect(float sw, float sh)
        {
            float mw = _map != null ? _map.width : 240f, mh = _map != null ? _map.height : 135f;
            float scale = Mathf.Min(sw / mw, sh / mh);
            return new Rect((sw - mw * scale) / 2f, (sh - mh * scale) / 2f, mw * scale, mh * scale);
        }

        private Color MarkerColor(int region)
        {
            int w = Campaign.Winner(region);
            if (w == 0) return SoldierWin;
            if (w == 1) return CitizenWin;
            return Campaign.IsUnlocked(region) ? Open : Locked;
        }

        private void DrawMarker(int region, Vector2 c, float size)
        {
            bool playable = Campaign.IsPlayable(region);
            float pulse = playable && CanChoose ? 1f + Mathf.Sin(Time.time * 5f) * 0.12f : 1f;
            float s = size * pulse * (region == _hover && playable ? 1.3f : 1f);

            GUI.color = new Color(0.1f, 0.1f, 0.15f, 1f);
            GUI.DrawTexture(new Rect(c.x - s / 2f - 2f, c.y - s / 2f - 2f, s + 4f, s + 4f), Texture2D.whiteTexture);
            GUI.color = MarkerColor(region);
            GUI.DrawTexture(new Rect(c.x - s / 2f, c.y - s / 2f, s, s), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void DrawInfoPanel(float sw, float sh)
        {
            float w = sw * 0.3f, x = sw - w - 16f, y = 16f;
            string guide = CanChoose ? "갈 지역을 클릭" : "방장이 지역 고르는 중...";

            string hover = "";
            if (_hover >= 0)
            {
                Campaign.Region r = Campaign.Regions[_hover];
                int win = Campaign.Winner(_hover);
                string state = win >= 0 ? $"{Campaign.TeamName(win)} 승리" :
                               !Campaign.IsUnlocked(_hover) ? "잠김 (다른 4개 지역 다 끝나야 열림)" : "도전 가능";
                hover = $"\n\n<b>{r.Name}</b> : {state}";
            }

            string text =
                $"<b>{guide}</b>\n" +
                $"<color=#E13732>■</color> 군인 승리 {Campaign.Wins(0)}곳   <color=#326EEB>■</color> 시민 승리 {Campaign.Wins(1)}곳\n" +
                "노량진은 마지막에만 열림" +
                hover +
                "\n\nEsc: 메뉴로";

            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(x - 10f, y - 6f, w + 20f, sh * 0.32f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(x, y, w, sh * 0.3f), text, _info);
        }

        private void DrawFinal(float sw, float sh)
        {
            int final = Campaign.FinalWinner;
            if (final < 0) return;

            Color c = final == 0 ? SoldierWin : CitizenWin;
            Shadow(new Rect(0, sh * 0.78f, sw, sh * 0.1f), $"최종 승리: {Campaign.TeamName(final)} 팀!", _big, c);

            if (!CanChoose) return;
            float bw = sw * 0.22f, bh = sh * 0.07f;
            if (GUI.Button(new Rect((sw - bw) / 2f, sh * 0.89f, bw, bh), "처음부터 다시", _button)) NewCampaign();
        }

        private static void Shadow(Rect r, string text, GUIStyle style, Color color)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, style);
            GUI.color = color;
            GUI.Label(r, text, style);
            GUI.color = Color.white;
        }
    }
}
