using System.Collections.Generic;
using Noryangjin.Core;
using Noryangjin.Network;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Noryangjin.UI
{
    public class MainMenu : MonoBehaviour
    {
        private enum Screen { Main, Join, HostLobby, Joining }

        [SerializeField] private Texture2D _background;
        [Tooltip("네트워크로 만들 캐릭터 프리팹 (방장이랑 참가자 둘 다 똑같아야 함)")]
        [SerializeField] private GameObject[] _networkPrefabs;

        private const string LastIpKey = "Noryangjin.LastIp";

        private Screen _screen = Screen.Main;
        private string _ip = "127.0.0.1";
        private List<string> _localIps = new();
        private GUIStyle _title, _button, _label, _small, _field;
        private int _styleHeight;
        private float _lobbyDelay;
        private bool _lobbyRequested;

        private void Start()
        {
            NetSession.Leave();
            NetSession.EnsureManager(_networkPrefabs);
            _ip = PlayerPrefs.GetString(LastIpKey, "127.0.0.1");
            _localIps = NetSession.LocalIPv4();
        }

        private void Update()
        {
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

        private void BuildStyles()
        {
            if (_title != null && _styleHeight == UnityEngine.Screen.height) return;
            _styleHeight = UnityEngine.Screen.height;
            int u = Mathf.Max(12, UnityEngine.Screen.height / 36);
            _title = new GUIStyle(GUI.skin.label) { fontSize = u * 3, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _label = new GUIStyle(GUI.skin.label) { fontSize = u, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _small = new GUIStyle(_label) { fontSize = Mathf.RoundToInt(u * 0.75f) };
            _button = new GUIStyle(GUI.skin.button) { fontSize = u, fontStyle = FontStyle.Bold };
            _field = new GUIStyle(GUI.skin.textField) { fontSize = u, alignment = TextAnchor.MiddleCenter };
        }

        private void OnGUI()
        {
            BuildStyles();
            float sw = UnityEngine.Screen.width, sh = UnityEngine.Screen.height;

            if (_background != null)
            {
                GUI.DrawTexture(new Rect(0, 0, sw, sh), _background, ScaleMode.ScaleAndCrop);
                GUI.color = new Color(0f, 0f, 0f, 0.45f);
                GUI.DrawTexture(new Rect(0, 0, sw, sh), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            Shadow(new Rect(0, sh * 0.12f, sw, sh * 0.15f), "노량진의 봄", _title, new Color(1f, 0.92f, 0.6f));

            float bw = Mathf.Min(sw * 0.4f, 520f), bh = sh * 0.08f, gap = sh * 0.02f;
            float x = (sw - bw) / 2f, y = sh * 0.38f;

            switch (_screen)
            {
                case Screen.Main: DrawMain(x, y, bw, bh, gap); break;
                case Screen.Join: DrawJoin(x, y, bw, bh, gap); break;
                case Screen.HostLobby: DrawHostLobby(x, y, bw, bh, gap); break;
                case Screen.Joining: DrawJoining(x, y, bw, bh, gap); break;
            }

            if (!string.IsNullOrEmpty(NetSession.LastMessage))
                Shadow(new Rect(0, sh - bh * 1.6f, sw, bh), NetSession.LastMessage, _label, new Color(1f, 0.55f, 0.5f));
        }

        private void DrawMain(float x, float y, float w, float h, float gap)
        {
            if (GUI.Button(new Rect(x, y, w, h), "방 만들기 (방장)", _button))
            {
                Campaign.Reset();
                if (NetSession.StartHost()) _screen = Screen.HostLobby;
                else NetSession.LastMessage = "방을 못 만듦 (포트 7777이 이미 쓰이는 중일 수 있음)";
            }
            y += h + gap;
            if (GUI.Button(new Rect(x, y, w, h), "참가하기", _button))
            {
                NetSession.LastMessage = null;
                _screen = Screen.Join;
            }
            y += h + gap;
            if (GUI.Button(new Rect(x, y, w, h), "한 PC에서 2명 (오프라인)", _button))
            {
                NetSession.Leave();
                Campaign.Reset();
                SceneManager.LoadScene(NetSession.LobbyScene);
            }
            y += h + gap;
            if (GUI.Button(new Rect(x, y, w, h), "종료", _button)) Application.Quit();
        }

        private void DrawJoin(float x, float y, float w, float h, float gap)
        {
            Shadow(new Rect(x, y, w, h), "방장 PC의 IP 주소", _label, Color.white);
            y += h;
            _ip = GUI.TextField(new Rect(x, y, w, h), _ip, 40, _field);
            y += h + gap;
            Shadow(new Rect(x, y, w, h * 0.6f), "같은 PC에서 창 2개로 할 때는 127.0.0.1", _small, new Color(0.85f, 0.85f, 0.85f));
            y += h * 0.6f + gap;
            if (GUI.Button(new Rect(x, y, w, h), "접속", _button))
            {
                PlayerPrefs.SetString(LastIpKey, _ip);
                Campaign.Reset();
                if (NetSession.StartClient(_ip)) _screen = Screen.Joining;
                else NetSession.LastMessage = "접속 시작 못 함 (IP 확인)";
            }
            y += h + gap;
            if (GUI.Button(new Rect(x, y, w, h), "뒤로", _button)) _screen = Screen.Main;
        }

        private void DrawHostLobby(float x, float y, float w, float h, float gap)
        {
            string ips = _localIps.Count > 0 ? string.Join("\n", _localIps) : "IP를 못 찾음 (네트워크 연결 확인)";
            Shadow(new Rect(x, y, w, h * 0.6f), "내 IP (참가자한테 알려주기)", _small, new Color(0.85f, 0.85f, 0.85f));
            y += h * 0.6f;
            float ipHeight = h * Mathf.Max(1, _localIps.Count) * 0.8f;
            Shadow(new Rect(x, y, w, ipHeight), ips, _label, new Color(0.7f, 1f, 0.7f));
            y += ipHeight + gap;

            bool joined = NetSession.ConnectedPlayers >= 2;
            Shadow(new Rect(x, y, w, h), joined ? "상대 들어옴! 지도로 이동..." : "상대 기다리는 중...", _label, joined ? new Color(0.7f, 1f, 0.7f) : Color.white);
            y += h + gap;
            if (GUI.Button(new Rect(x, y, w, h), "취소", _button))
            {
                NetSession.Leave();
                _screen = Screen.Main;
            }
        }

        private void DrawJoining(float x, float y, float w, float h, float gap)
        {
            bool connected = NetSession.Manager != null && NetSession.Manager.IsConnectedClient;
            string text = connected ? "접속 완료! 지도로 이동하는 중..." : $"{_ip} 에 접속하는 중...";
            Shadow(new Rect(x, y, w, h * 1.5f), text, _label, Color.white);
            y += h * 1.5f + gap;
            if (GUI.Button(new Rect(x, y, w, h), "취소", _button))
            {
                NetSession.Leave();
                _screen = Screen.Join;
            }
        }

        private static void Shadow(Rect r, string text, GUIStyle style, Color color)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, style);
            GUI.color = color;
            GUI.Label(r, text, style);
            GUI.color = Color.white;
        }
    }
}
