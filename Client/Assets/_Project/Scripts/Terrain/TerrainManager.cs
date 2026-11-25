using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Noryangjin.Terrain
{
    /// <summary>
    /// 지형 Tilemap 관리: 폭발 시 반경 안의 블록을 지운다.
    /// 충돌(Tilemap Collider 2D + Composite Collider 2D)은 Unity가 자동으로 갱신한다.
    /// 지형 Tilemap(Terrain) 오브젝트에 붙인다.
    /// </summary>
    [RequireComponent(typeof(Tilemap))]
    public class TerrainManager : MonoBehaviour
    {
        public static TerrainManager Instance { get; private set; }

        [Tooltip("부서지지 않는 타일 (없으면 비워둠)")]
        [SerializeField] private TileBase[] _indestructibleTiles;

        [Header("표면 갱신 (선택)")]
        [Tooltip("땅 속 타일 (ground)")]
        [SerializeField] private TileBase _fillTile;
        [Tooltip("맨 윗면 타일 (ground_top). 폭발로 새로 드러난 윗면을 이 타일로 바꾼다")]
        [SerializeField] private TileBase _topTile;

        private Tilemap _tilemap;
        private readonly HashSet<TileBase> _indestructible = new();
        private readonly List<Vector3Int> _cells = new();
        private readonly List<Collider2D> _nearby = new();

        /// <summary>폭발로 블록이 지워진 뒤 호출 (위치, 반경, 지운 블록 수). 이펙트/네트워크용.</summary>
        public event Action<Vector2, float, int> Exploded;

        public Tilemap Tilemap => _tilemap;

        private void Awake()
        {
            Instance = this;
            _tilemap = GetComponent<Tilemap>();
            foreach (TileBase t in _indestructibleTiles)
                if (t != null) _indestructible.Add(t);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// worldPos 중심, radius(칸 단위) 원 안의 블록을 지운다. 지운 블록 수를 돌려준다.
        /// </summary>
        public int Explode(Vector2 worldPos, float radius)
        {
            Vector3Int center = _tilemap.WorldToCell(worldPos);
            int r = Mathf.CeilToInt(radius);
            float r2 = radius * radius;

            _cells.Clear();
            for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                var cell = new Vector3Int(center.x + dx, center.y + dy, 0);
                Vector2 cellCenter = _tilemap.GetCellCenterWorld(cell);
                if ((cellCenter - worldPos).sqrMagnitude > r2) continue;   // 원 밖

                TileBase tile = _tilemap.GetTile(cell);
                if (tile == null || _indestructible.Contains(tile)) continue; // 빈칸, 기반암
                _cells.Add(cell);
            }

            if (_cells.Count > 0)
            {
                // 칸마다 SetTile 하지 않고 한 번에 지운다 (충돌 재계산도 한 번)
                _tilemap.SetTiles(_cells.ToArray(), new TileBase[_cells.Count]);
                RefreshExposedTops();
                WakeBodiesNear(worldPos, radius + 3f);
            }

            Exploded?.Invoke(worldPos, radius, _cells.Count);
            return _cells.Count;
        }

        /// <summary>해당 위치에 블록이 있는가</summary>
        public bool IsSolid(Vector2 worldPos) => _tilemap.GetTile(_tilemap.WorldToCell(worldPos)) != null;

        // 지워진 칸 바로 아래가 속 타일이면 윗면 타일로 바꿔서 경계선이 보이게 한다
        private void RefreshExposedTops()
        {
            if (_fillTile == null || _topTile == null) return;
            foreach (Vector3Int cell in _cells)
            {
                Vector3Int below = cell + Vector3Int.down;
                if (_tilemap.GetTile(below) == _fillTile) _tilemap.SetTile(below, _topTile);
            }
        }

        // 멈춰서 잠든 물체는 발밑이 사라져도 안 떨어질 수 있으므로 깨운다
        private void WakeBodiesNear(Vector2 pos, float range)
        {
            var filter = new ContactFilter2D { useTriggers = true };
            int n = Physics2D.OverlapCircle(pos, range, filter, _nearby);
            for (int i = 0; i < n; i++)
            {
                Rigidbody2D rb = _nearby[i].attachedRigidbody;
                if (rb != null && rb.bodyType == RigidbodyType2D.Dynamic) rb.WakeUp();
            }
        }
    }
}
