using System.Collections.Generic;
using Noryangjin.Core;
using Noryangjin.Network;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Noryangjin.UI
{
    public class MainMenu : MonoBehaviour
    {
        private enum Screen { Main, Join, HostLobby, Joining }

        [Tooltip("시작 화면 배경 (start.png)")]
        [SerializeField] private Texture2D _background;
        [Tooltip("처음 켤 때 잠깐 뜨는 제목 글씨 (노량진의 봄.png)")]
        [SerializeField] private Texture2D _splashTitle;
        [Tooltip("네트워크로 만들 캐릭터 프리팹 (방장이랑 참가자 둘 다 똑같아야 함)")]
        [SerializeField] private GameObject[] _networkPrefabs;

        [Header("인트로")]
        [SerializeField] private float _splashFadeIn = 0.8f;
        [SerializeField] private float _splashHold = 1.5f;
        [SerializeField] private float _splashFadeOut = 0.7f;
        [SerializeField] private float _menuFadeIn = 0.6f;

        [Header("버튼 위치 (배경 그림 기준 0~1)")]
        [Tooltip("버튼 4개 들어갈 땅 부분 (x, y, 가로, 세로), y는 위에서부터")]
        [SerializeField] private Rect _buttonArea = new(0.52f, 0.74f, 0.45f, 0.215f);

        private const string LastIpKey = "Noryangjin.LastIp";
        private const float SplashDelay = 0.3f;

        private static bool _splashShown;

        private Screen _screen = Screen.Main;
        private string _ip = "127.0.0.1";
        private List<string> _localIps = new();
        private GUIStyle _button, _label, _rich, _small, _field, _message;
        private Texture2D _btnNormal, _btnHover, _btnActive, _panel;
        private int _styleHeight;
        private float _lobbyDelay;
        private bool _lobbyRequested;
        private float _time;

        private float SplashEnd => SplashDelay + _splashFadeIn + _splashHold + _splashFadeOut;
        private bool InSplash => !_splashShown && _time < SplashEnd;

        private void Start()
        {
            NetSession.Leave();
            NetSession.EnsureManager(_networkPrefabs);
            _ip = PlayerPrefs.GetString(LastIpKey, "127.0.0.1");
            _localIps = NetSession.LocalIPv4();
            if (_splashShown || _splashTitle == null)
            {
                _splashShown = true;
                _time = float.MaxValue / 2f;
            }
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (!_splashShown)
            {
                _time += dt;
                if (_time > SplashDelay && _time < SplashEnd && SkipPressed()) _time = SplashEnd;
                if (_time >= SplashEnd) _splashShown = true;
            }
            else if (_time < float.MaxValue / 4f)
            {
                _time += dt;
            }

            if (_screen == Screen.Joining && !NetSession.IsNetworked && NetSession.LastMessage != null)
                _screen = Screen.Join;

            if (_screen == Screen.HostLobby && NetSession.ConnectedPlayers >= 2)
            {
                _lobbyDelay += Time.deltaTime;
                if (_lobbyDelay > 1f && !_lobbyRequested)
                {
                    _lobbyRequested = true;
                    NetSession.StartLobby();
                }
            }
            else
            {
                _lobbyDelay = 0f;
            }
        }

        private static bool SkipPressed()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            return (kb != null && kb.anyKey.wasPressedThisFrame) || (mouse != null && mouse.leftButton.wasPressedThisFrame);
        }

        private static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private void OnDestroy()
        {
            foreach (Texture2D t in new[] { _btnNormal, _btnHover, _btnActive, _panel })
                if (t != null) Destroy(t);
        }

        private void BuildStyles()
        {
            if (_button != null && _styleHeight == UnityEngine.Screen.height) return;
            _styleHeight = UnityEngine.Screen.height;
            int u = Mathf.Max(12, UnityEngine.Screen.height / 36);

            if (_btnNormal == null)
            {
                _btnNormal = Solid(new Color(0.07f, 0.07f, 0.12f, 0.82f));
                _btnHover = Solid(new Color(0.96f, 0.80f, 0.26f, 0.95f));
                _btnActive = Solid(new Color(0.80f, 0.62f, 0.15f, 1f));
                _panel = Solid(new Color(0.07f, 0.07f, 0.12f, 0.75f));
            }

            _button = new GUIStyle(GUI.skin.button) { fontSize = u, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _button.normal.background = _btnNormal;
            _button.focused.background = _btnNormal;
            _button.hover.background = _btnHover;
            _button.active.background = _btnActive;
            _button.normal.textColor = Color.white;
            _button.focused.textColor = Color.white;
            _button.hover.textColor = new Color(0.1f, 0.1f, 0.15f);
            _button.active.textColor = new Color(0.1f, 0.1f, 0.15f);
            _button.border = new RectOffset(0, 0, 0, 0);

            _label = new GUIStyle(GUI.skin.label) { fontSize = u, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _rich = new GUIStyle(_label) { richText = true };
            _small = new GUIStyle(_label) { fontSize = Mathf.RoundToInt(u * 0.72f) };
            _message = new GUIStyle(_small) { alignment = TextAnchor.MiddleRight };
            _field = new GUIStyle(GUI.skin.textField) { fontSize = u, alignment = TextAnchor.MiddleCenter };
        }

        private void OnGUI()
        {
            BuildStyles();
            float sw = UnityEngine.Screen.width, sh = UnityEngine.Screen.height;

            if (!_splashShown)
            {
                DrawSplash(sw, sh);
                return;
            }

            if (_background != null) GUI.DrawTexture(BackgroundRect(sw, sh), _background);

            switch (_screen)
            {
                case Screen.Main: DrawMain(); break;
                case Screen.Join: DrawJoin(); break;
                case Screen.HostLobby: DrawHostLobby(); break;
                case Screen.Joining: DrawJoining(); break;
            }

            if (!string.IsNullOrEmpty(NetSession.LastMessage))
            {
                Rect area = ButtonArea(sw, sh);
                Shadow(new Rect(area.x - area.width, area.yMax, area.width * 2f, sh - area.yMax), NetSession.LastMessage, _message, new Color(1f, 0.6f, 0.55f));
            }

            float since = _time - SplashEnd;
            if (since >= 0f && since < _menuFadeIn)
            {
                GUI.color = new Color(0f, 0f, 0f, 1f - since / _menuFadeIn);
                GUI.DrawTexture(new Rect(0, 0, sw, sh), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
        }

        private void DrawSplash(float sw, float sh)
        {
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, sw, sh), Texture2D.whiteTexture);

            float t = _time - SplashDelay;
            float alpha = t < 0f ? 0f
                : t < _splashFadeIn ? t / _splashFadeIn
                : t < _splashFadeIn + _splashHold ? 1f
                : 1f - (t - _splashFadeIn - _splashHold) / _splashFadeOut;
            alpha = Mathf.Clamp01(alpha);

            float w = Mathf.Min(sw * 0.6f, _splashTitle.width * 2f);
            float h = w * _splashTitle.height / _splashTitle.width;
            float rise = (1f - alpha) * sh * 0.015f;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(new Rect((sw - w) / 2f, (sh - h) / 2f + rise, w, h), _splashTitle);
            GUI.color = Color.white;
        }

        private Rect BackgroundRect(float sw, float sh)
        {
            if (_background == null) return new Rect(0, 0, sw, sh);
            float scale = Mathf.Max(sw / _background.width, sh / _background.height);
            float w = _background.width * scale, h = _background.height * scale;
            return new Rect((sw - w) / 2f, (sh - h) / 2f, w, h);
        }

        private Rect ButtonArea(float sw, float sh)
        {
            Rect img = BackgroundRect(sw, sh);
            var r = new Rect(img.x + _buttonArea.x * img.width, img.y + _buttonArea.y * img.height,
                             _buttonArea.width * img.width, _buttonArea.height * img.height);
            return Rect.MinMaxRect(Mathf.Max(12f, r.x), Mathf.Max(12f, r.y), Mathf.Min(r.xMax, sw - 12f), Mathf.Min(r.yMax, sh - 12f));
        }

        private Rect Cell(int col, int row, int colSpan = 1)
        {
            Rect a = ButtonArea(UnityEngine.Screen.width, UnityEngine.Screen.height);
            float gap = a.height * 0.1f;
            float cw = (a.width - gap) / 2f, ch = (a.height - gap) / 2f;
            return new Rect(a.x + col * (cw + gap), a.y + row * (ch + gap), cw * colSpan + gap * (colSpan - 1), ch);
        }

        private void DrawMain()
        {
            if (GUI.Button(Cell(0, 0), "방 만들기", _button))
            {
                Campaign.Reset();
                if (NetSession.StartHost()) _screen = Screen.HostLobby;
                else NetSession.LastMessage = "방을 못 만듦 (포트 7777이 이미 쓰이는 중일 수 있음)";
            }
            if (GUI.Button(Cell(1, 0), "참가하기", _button))
            {
                NetSession.LastMessage = null;
                _screen = Screen.Join;
            }
            if (GUI.Button(Cell(0, 1), "한 PC에서 2명", _button))
            {
                NetSession.Leave();
                Campaign.Reset();
                SceneManager.LoadScene(NetSession.LobbyScene);
            }
            if (GUI.Button(Cell(1, 1), "종료", _button)) Application.Quit();
        }

        private void DrawJoin()
        {
            Rect row = Cell(0, 0, 2);
            GUI.DrawTexture(row, _panel);
            float labelW = row.width * 0.34f;
            Shadow(new Rect(row.x, row.y, labelW, row.height), $"방장 IP\n<size={_small.fontSize}>같은 PC는 127.0.0.1</size>", _rich, Color.white);
            float pad = row.height * 0.15f;
            _ip = GUI.TextField(new Rect(row.x + labelW, row.y + pad, row.width - labelW - pad, row.height - pad * 2f), _ip, 40, _field);

            if (GUI.Button(Cell(0, 1), "접속", _button))
            {
                PlayerPrefs.SetString(LastIpKey, _ip);
                Campaign.Reset();
                if (NetSession.StartClient(_ip)) _screen = Screen.Joining;
                else NetSession.LastMessage = "접속 시작 못 함 (IP 확인)";
            }
            if (GUI.Button(Cell(1, 1), "뒤로", _button)) _screen = Screen.Main;
        }

        private void DrawHostLobby()
        {
            Rect row = Cell(0, 0, 2);
            GUI.DrawTexture(row, _panel);
            string ips = _localIps.Count > 0 ? string.Join("  /  ", _localIps) : "IP를 못 찾음 (네트워크 확인)";
            Shadow(row, $"<size={_small.fontSize}>내 IP (참가자한테 알려주기)</size>\n<color=#B4FFB4>{ips}</color>", _rich, Color.white);

            bool joined = NetSession.ConnectedPlayers >= 2;
            Rect status = Cell(0, 1);
            GUI.DrawTexture(status, _panel);
            Shadow(status, joined ? "상대 들어옴!" : "상대 기다리는 중...", _label, joined ? new Color(0.7f, 1f, 0.7f) : Color.white);
            if (GUI.Button(Cell(1, 1), "취소", _button))
            {
                NetSession.Leave();
                _screen = Screen.Main;
            }
        }

        private void DrawJoining()
        {
            bool connected = NetSession.Manager != null && NetSession.Manager.IsConnectedClient;
            Rect row = Cell(0, 0, 2);
            GUI.DrawTexture(row, _panel);
            Shadow(row, connected ? "접속 완료! 지도로 이동하는 중..." : $"{_ip} 에 접속하는 중...", _label, Color.white);
            if (GUI.Button(Cell(1, 1), "취소", _button))
            {
                NetSession.Leave();
                _screen = Screen.Join;
            }
        }

        private static void Shadow(Rect r, string text, GUIStyle style, Color color)
        {
            string plain = style.richText ? System.Text.RegularExpressions.Regex.Replace(text, "</?color[^>]*>", "") : text;
            GUI.color = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), plain, style);
            GUI.color = color;
            GUI.Label(r, text, style);
            GUI.color = Color.white;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _splashShown = false;
    }
}
