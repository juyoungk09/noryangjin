using Noryangjin.Core;
using Noryangjin.Network;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Noryangjin.Terrain
{
    [RequireComponent(typeof(TerrainManager))]
    public class StageRuntime : MonoBehaviour
    {
        public static StageRuntime Instance { get; private set; }

        [Tooltip("카메라 뒤 배경 (Main Camera > Background)")]
        [SerializeField] private SpriteRenderer _background;
        [Tooltip("지역 순서대로 배경 (노량진, 수원, 대전, 광주, 부산)")]
        [SerializeField] private Sprite[] _regionBackgrounds = new Sprite[5];

        private int _builtRegion = -1;

        private void Awake()
        {
            Instance = this;
            if (NetSession.IsAuthority) Build(Campaign.SelectedRegion);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Build(int region)
        {
            if (region < 0 || region >= Campaign.Regions.Length || region == _builtRegion) return;

            var terrain = GetComponent<TerrainManager>();
            var tilemap = GetComponent<Tilemap>();
            if (terrain.TopTile == null || terrain.FillTile == null)
            {
                Debug.LogWarning("[StageRuntime] TerrainManager에 윗면/속 타일이 없어서 지형을 못 만듦");
                return;
            }

            StageGenerator.Layout layout = StageGenerator.Generate(Campaign.Regions[region].Id);
            StageGenerator.Paint(tilemap, layout, terrain.TopTile, terrain.FillTile, terrain.AnchorTile);

            var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            if (follow != null)
            {
                Rect b = follow.Bounds;
                follow.Bounds = new Rect(0f, b.y, layout.Width, b.height);
            }

            if (_background != null && region < _regionBackgrounds.Length && _regionBackgrounds[region] != null)
                _background.sprite = _regionBackgrounds[region];

            _builtRegion = region;
            Debug.Log($"[StageRuntime] {Campaign.Regions[region].Name} 지형 생성");
        }
    }
}
