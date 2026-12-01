using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Noryangjin.UI
{
    public class StoryPlayer : MonoBehaviour
    {
        [Serializable]
        public class Portrait
        {
            public string id;
            public Sprite sprite;
        }

        [Tooltip("대사 데이터 (Data/Story/story.json)")]
        [SerializeField] private TextAsset _json;
        [Tooltip("JSON의 left/right에 쓰는 id랑 그림 연결")]
        [SerializeField] private List<Portrait> _portraits = new();
        [Tooltip("1초에 나오는 글자 수")]
        [SerializeField] private float _charsPerSecond = 30f;
        [Tooltip("초상화 그림에서 이 픽셀 높이를 기본 크기로 봄 (사진 초상화끼리 크기 맞추기용)")]
        [SerializeField] private float _portraitReferencePixels = 620f;

        private StoryData _data = new();
        private readonly Dictionary<string, int> _sceneIndex = new();
        private readonly Dictionary<string, Sprite> _portraitMap = new();

        private int _scene = -1;
        private int _line;
        private float _shownChars;
        private string _left;
        private string _right;
        private Action _onFinished;

        private GUIStyle _textStyle, _nameStyle, _hintStyle, _buttonStyle;
        private int _styleHeight;

        public bool IsPlaying => _scene >= 0;
        public int SceneIndex => _scene;
        public int LineIndex => _line;
        public bool Interactive { get; set; } = true;
        public string WaitingText { get; set; } = "방장이 넘기는 중...";

        private void Awake()
        {
            if (_json != null)
            {
                try
                {
                    _data = JsonUtility.FromJson<StoryData>(_json.text) ?? new StoryData();
                }
                catch (Exception e)
                {
                    Debug.LogError("[StoryPlayer] story.json 읽기 실패: " + e.Message);
                    _data = new StoryData();
                }
            }

            for (int i = 0; i < _data.scenes.Length; i++)
                if (!string.IsNullOrEmpty(_data.scenes[i].id)) _sceneIndex[_data.scenes[i].id] = i;

            foreach (Portrait p in _portraits)
                if (p != null && !string.IsNullOrEmpty(p.id) && p.sprite != null) _portraitMap[p.id] = p.sprite;

            foreach (PortraitAlias a in _data.aliases)
                if (a != null && !string.IsNullOrEmpty(a.id) && !_portraitMap.ContainsKey(a.id) &&
                    !string.IsNullOrEmpty(a.use) && _portraitMap.TryGetValue(a.use, out Sprite s))
                    _portraitMap[a.id] = s;
        }

        private static int VisibleLength(string text) => string.IsNullOrEmpty(text) ? 0 : text.Length;
        private static bool HasTags(string text) => !string.IsNullOrEmpty(text) && text.IndexOf('<') >= 0;

        public bool Has(string sceneId) => !string.IsNullOrEmpty(sceneId) && _sceneIndex.ContainsKey(sceneId);

        public bool Play(string sceneId, Action onFinished)
        {
            if (!Has(sceneId) || _data.scenes[_sceneIndex[sceneId]].lines.Length == 0)
            {
                onFinished?.Invoke();
                return false;
            }
            _onFinished = onFinished;
            SetState(_sceneIndex[sceneId], 0);
            return true;
        }

        public void SetState(int scene, int line)
        {
            if (scene < 0 || scene >= _data.scenes.Length)
            {
                _scene = -1;
                return;
            }
            if (scene == _scene && line == _line) return;

            if (scene != _scene)
            {
                _left = null;
                _right = null;
            }
            _scene = scene;
            _line = Mathf.Clamp(line, 0, _data.scenes[scene].lines.Length - 1);
            _shownChars = HasTags(_data.scenes[_scene].lines[_line].text) ? VisibleLength(_data.scenes[_scene].lines[_line].text) : 0f;
            ApplyPortraits(_data.scenes[_scene].lines[_line]);
        }

        public void Stop()
        {
            _scene = -1;
            _onFinished = null;
        }

        private void ApplyPortraits(StoryLine l)
        {
            if (!string.IsNullOrEmpty(l.left)) _left = l.left == "-" ? null : l.left;
            if (!string.IsNullOrEmpty(l.right)) _right = l.right == "-" ? null : l.right;
        }

        private StoryLine CurrentLine => IsPlaying ? _data.scenes[_scene].lines[_line] : null;

        private void Update()
        {
            if (!IsPlaying) return;
            StoryLine l = CurrentLine;
            int total = string.IsNullOrEmpty(l.text) ? 0 : l.text.Length;
            _shownChars = Mathf.Min(total, _shownChars + _charsPerSecond * Time.deltaTime);

            if (!Interactive) return;
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            bool next = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) ||
                        (mouse != null && mouse.leftButton.wasPressedThisFrame && !OverSkipButton(mouse.position.ReadValue()));
            if (next) Advance();
        }

        private void Advance()
        {
            StoryLine l = CurrentLine;
            int total = string.IsNullOrEmpty(l.text) ? 0 : l.text.Length;
            if (_shownChars < total)
            {
                _shownChars = total;
                return;
            }

            if (_line + 1 < _data.scenes[_scene].lines.Length)
            {
                _line++;
                _shownChars = HasTags(CurrentLine.text) ? VisibleLength(CurrentLine.text) : 0f;
                ApplyPortraits(CurrentLine);
                return;
            }
            Finish();
        }

        private void Finish()
        {
            _scene = -1;
            Action done = _onFinished;
            _onFinished = null;
            done?.Invoke();
        }

        private Rect SkipRect => new Rect(Screen.width - Screen.width * 0.14f - 16f, 16f, Screen.width * 0.14f, Screen.height * 0.06f);

        private bool OverSkipButton(Vector2 screenPos)
        {
            Vector2 gui = new Vector2(screenPos.x, Screen.height - screenPos.y);
            return SkipRect.Contains(gui);
        }

        private void BuildStyles()
        {
            if (_textStyle != null && _styleHeight == Screen.height) return;
            _styleHeight = Screen.height;
            int u = Mathf.Max(12, Screen.height / 34);
            _textStyle = new GUIStyle(GUI.skin.label) { fontSize = u, wordWrap = true, alignment = TextAnchor.UpperLeft, richText = true };
            _nameStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(u * 1.1f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _hintStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(u * 0.75f), alignment = TextAnchor.LowerRight };
            _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(u * 0.8f), fontStyle = FontStyle.Bold };
        }

        private void OnGUI()
        {
            if (!IsPlaying) return;
            GUI.depth = -10;
            BuildStyles();

            float sw = Screen.width, sh = Screen.height;
            StoryLine l = CurrentLine;

            bool black = l.bg == "black";
            GUI.color = black ? Color.black : new Color(0f, 0f, 0f, 0.35f);
            GUI.DrawTexture(new Rect(0, 0, sw, sh), Texture2D.whiteTexture);
            GUI.color = Color.white;

            if (black)
            {
                DrawBlackScreenText(l, sw, sh);
                return;
            }

            float boxH = sh * 0.28f;
            float boxY = sh - boxH - 16f;
            float portraitH = sh * 0.62f;

            DrawPortrait(_left, false, l.speaker == "left", portraitH, boxY);
            bool radioFace = l.speaker == "radio" && !string.IsNullOrEmpty(l.right) && l.right != "-";
            DrawPortrait(_right, true, l.speaker == "right" || radioFace, portraitH, boxY);

            var box = new Rect(24f, boxY, sw - 48f, boxH);
            GUI.color = new Color(0.08f, 0.08f, 0.12f, 0.92f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = new Color(1f, 0.92f, 0.6f, 1f);
            GUI.DrawTexture(new Rect(box.x, box.y, box.width, 3f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            if (!string.IsNullOrEmpty(l.name))
            {
                float nw = Mathf.Max(sw * 0.16f, l.name.Length * _nameStyle.fontSize * 1.2f);
                float nx = l.speaker == "right" || l.speaker == "radio" || l.speaker == "voice" ? box.xMax - nw - 24f : box.x + 24f;
                var nameRect = new Rect(nx, box.y - _nameStyle.fontSize * 1.8f, nw, _nameStyle.fontSize * 1.8f);
                GUI.color = l.speaker == "radio" ? new Color(0.6f, 0.85f, 1f, 1f) : new Color(1f, 0.92f, 0.6f, 1f);
                GUI.DrawTexture(nameRect, Texture2D.whiteTexture);
                GUI.color = new Color(0.12f, 0.1f, 0.08f, 1f);
                GUI.Label(nameRect, l.name, _nameStyle);
                GUI.color = Color.white;
            }

            string text = l.text ?? "";
            string shown = text.Substring(0, Mathf.Clamp(Mathf.FloorToInt(_shownChars), 0, text.Length));
            GUI.Label(new Rect(box.x + 32f, box.y + 24f, box.width - 64f, box.height - 48f), shown, _textStyle);

            string hint = Interactive ? (_shownChars >= text.Length ? "▼ 클릭 / Space" : "") : WaitingText;
            GUI.color = new Color(1f, 1f, 1f, 0.6f + Mathf.Sin(Time.time * 4f) * 0.3f);
            GUI.Label(new Rect(box.x, box.y, box.width - 24f, box.height - 12f), hint, _hintStyle);
            GUI.color = Color.white;

            if (Interactive && GUI.Button(SkipRect, "건너뛰기 ▶▶", _buttonStyle)) Finish();
        }

        private void DrawBlackScreenText(StoryLine l, float sw, float sh)
        {
            string text = l.text ?? "";
            string shown = HasTags(text) ? text : text.Substring(0, Mathf.Clamp(Mathf.FloorToInt(_shownChars), 0, text.Length));
            var style = new GUIStyle(_textStyle) { alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(sw * 0.1f, sh * 0.3f, sw * 0.8f, sh * 0.4f), shown, style);

            string hint = Interactive ? (_shownChars >= text.Length ? "▼" : "") : WaitingText;
            GUI.color = new Color(1f, 1f, 1f, 0.5f + Mathf.Sin(Time.time * 4f) * 0.3f);
            GUI.Label(new Rect(0, sh * 0.85f, sw - 32f, sh * 0.1f), hint, _hintStyle);
            GUI.color = Color.white;

            if (Interactive && GUI.Button(SkipRect, "건너뛰기 ▶▶", _buttonStyle)) Finish();
        }

        private void DrawPortrait(string id, bool rightSide, bool speaking, float height, float boxY)
        {
            if (string.IsNullOrEmpty(id) || !_portraitMap.TryGetValue(id, out Sprite sprite) || sprite == null) return;

            Rect tr = sprite.textureRect;
            Texture2D tex = sprite.texture;
            float aspect = tr.width / tr.height;
            float baseH = sprite.rect.height >= 100f ? height * sprite.rect.height / _portraitReferencePixels : height;
            float maxH = boxY + height * 0.08f - Screen.height * 0.03f;
            float h = Mathf.Min(baseH, maxH) * (speaking ? 1f : 0.92f);
            float w = h * aspect;
            float x = rightSide ? Screen.width - w - Screen.width * 0.04f : Screen.width * 0.04f;
            float y = boxY + height * 0.08f - h;

            var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
            if (rightSide) uv = new Rect(uv.xMax, uv.y, -uv.width, uv.height);

            GUI.color = speaking ? Color.white : new Color(0.45f, 0.45f, 0.5f, 1f);
            GUI.DrawTextureWithTexCoords(new Rect(x, y, w, h), tex, uv);
            GUI.color = Color.white;
        }
    }
}
