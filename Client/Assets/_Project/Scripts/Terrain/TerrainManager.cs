using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
using Random = UnityEngine.Random;

namespace Noryangjin.Terrain
{
    [RequireComponent(typeof(Tilemap))]
    public class TerrainManager : MonoBehaviour
    {
        public static TerrainManager Instance { get; private set; }

        [Tooltip("안 부서지는 타일 (없으면 비워둠). 떠 있는 땅 찾을 때 바닥처럼 기준이 됨")]
        [SerializeField] private TileBase[] _indestructibleTiles;

        [Header("윗면 바꾸기 (안 써도 됨)")]
        [Tooltip("땅 속 타일 (ground)")]
        [SerializeField] private TileBase _fillTile;
        [Tooltip("맨 위 타일 (ground_top). 터져서 새로 드러난 윗면을 이걸로 바꿈")]
        [SerializeField] private TileBase _topTile;

        [Header("떠 있는 땅 (BFS)")]
        [Tooltip("터지고 나서 바닥이랑 끊긴 블록 무너뜨림")]
        [SerializeField] private bool _dropFloatingChunks = true;
        [Tooltip("무너지는 블록 파편으로 튀게 함")]
        [SerializeField] private bool _spawnDebris = true;
        [SerializeField] private float _debrisLifetime = 2.5f;
        [SerializeField] private int _maxDebris = 300;

        private Tilemap _tilemap;
        private readonly HashSet<TileBase> _indestructible = new();
        private readonly List<Vector3Int> _cells = new();
        private readonly List<Vector3Int> _floating = new();
        private readonly List<Collider2D> _nearby = new();
        private readonly Queue<Vector2Int> _queue = new();

        private static readonly int[] Dx = { 1, -1, 0, 0 };
        private static readonly int[] Dy = { 0, 0, 1, -1 };

        public event Action<Vector2, float, int> Exploded;

        public int LastVisitedCount { get; private set; }
        public int LastFloatingCount { get; private set; }

        public Tilemap Tilemap => _tilemap;
        public TileBase TopTile => _topTile;
        public TileBase FillTile => _fillTile;
        public TileBase AnchorTile => _indestructibleTiles != null && _indestructibleTiles.Length > 0 ? _indestructibleTiles[0] : null;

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
                if ((cellCenter - worldPos).sqrMagnitude > r2) continue;

                TileBase tile = _tilemap.GetTile(cell);
                if (tile == null || _indestructible.Contains(tile)) continue;
                _cells.Add(cell);
            }

            if (_cells.Count > 0)
            {
                _tilemap.SetTiles(_cells.ToArray(), new TileBase[_cells.Count]);

                if (_dropFloatingChunks)
                {
                    int floating = RemoveFloatingChunks();
                    if (floating > 0)
                        Debug.Log($"[TerrainManager] BFS: 바닥과 연결된 블록 {LastVisitedCount}개 방문, 떠 있는 블록 {floating}개 무너짐");
                }

                RefreshExposedTops();
                WakeBodiesNear(worldPos, radius + 3f);
            }

            Exploded?.Invoke(worldPos, radius, _cells.Count);
            return _cells.Count;
        }

        public bool IsSolid(Vector2 worldPos) => _tilemap.GetTile(_tilemap.WorldToCell(worldPos)) != null;

        private int RemoveFloatingChunks()
        {
            BoundsInt b = _tilemap.cellBounds;
            int w = b.size.x, h = b.size.y;
            LastVisitedCount = 0;
            LastFloatingCount = 0;
            if (w <= 0 || h <= 0) return 0;

            TileBase[] tiles = _tilemap.GetTilesBlock(b);
            var visited = new bool[w * h];
            _queue.Clear();

            for (int i = 0; i < tiles.Length; i++)
            {
                if (tiles[i] == null) continue;
                bool bottomRow = i < w;
                if (bottomRow || _indestructible.Contains(tiles[i]))
                {
                    visited[i] = true;
                    _queue.Enqueue(new Vector2Int(i % w, i / w));
                }
            }

            while (_queue.Count > 0)
            {
                Vector2Int cur = _queue.Dequeue();
                LastVisitedCount++;
                for (int d = 0; d < 4; d++)
                {
                    int nx = cur.x + Dx[d], ny = cur.y + Dy[d];
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int ni = ny * w + nx;
                    if (visited[ni] || tiles[ni] == null) continue;
                    visited[ni] = true;
                    _queue.Enqueue(new Vector2Int(nx, ny));
                }
            }

            _floating.Clear();
            for (int i = 0; i < tiles.Length; i++)
                if (tiles[i] != null && !visited[i])
                    _floating.Add(new Vector3Int(b.xMin + i % w, b.yMin + i / w, 0));

            LastFloatingCount = _floating.Count;
            if (_floating.Count == 0) return 0;

            if (_spawnDebris)
                for (int i = 0; i < _floating.Count && i < _maxDebris; i++)
                    SpawnDebris(_floating[i]);

            _tilemap.SetTiles(_floating.ToArray(), new TileBase[_floating.Count]);
            _cells.AddRange(_floating);
            return _floating.Count;
        }

        private void SpawnDebris(Vector3Int cell)
        {
            Sprite sprite = _tilemap.GetSprite(cell);
            if (sprite == null) return;

            var go = new GameObject("Debris");
            go.transform.position = _tilemap.GetCellCenterWorld(cell);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 5;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3f;
            rb.linearVelocity = new Vector2(Random.Range(-1.5f, 1.5f), Random.Range(0f, 2f));
            rb.angularVelocity = Random.Range(-180f, 180f);
            Destroy(go, _debrisLifetime);
        }

        private void RefreshExposedTops()
        {
            if (_fillTile == null || _topTile == null) return;
            foreach (Vector3Int cell in _cells)
            {
                Vector3Int below = cell + Vector3Int.down;
                if (_tilemap.GetTile(below) == _fillTile) _tilemap.SetTile(below, _topTile);
            }
        }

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

        public event Action<Vector2, Vector2, float, int> Dug;

        public int DigLine(Vector2 from, Vector2 to, float radius)
        {
            Vector3Int a = _tilemap.WorldToCell(from);
            Vector3Int b = _tilemap.WorldToCell(to);
            int r = Mathf.CeilToInt(radius);
            float r2 = radius * radius;

            _cells.Clear();
            for (int y = Mathf.Min(a.y, b.y) - r; y <= Mathf.Max(a.y, b.y) + r; y++)
            for (int x = Mathf.Min(a.x, b.x) - r; x <= Mathf.Max(a.x, b.x) + r; x++)
            {
                var cell = new Vector3Int(x, y, 0);
                Vector2 c = _tilemap.GetCellCenterWorld(cell);
                if (DistanceSqToSegment(c, from, to) > r2) continue;

                TileBase tile = _tilemap.GetTile(cell);
                if (tile == null || _indestructible.Contains(tile)) continue;
                _cells.Add(cell);
            }

            if (_cells.Count > 0)
            {
                _tilemap.SetTiles(_cells.ToArray(), new TileBase[_cells.Count]);
                if (_dropFloatingChunks)
                {
                    int floating = RemoveFloatingChunks();
                    if (floating > 0)
                        Debug.Log($"[TerrainManager] BFS: 바닥과 연결된 블록 {LastVisitedCount}개 방문, 떠 있는 블록 {floating}개 무너짐");
                }
                RefreshExposedTops();
                WakeBodiesNear((from + to) * 0.5f, Vector2.Distance(from, to) * 0.5f + radius + 3f);
            }

            Dug?.Invoke(from, to, radius, _cells.Count);
            return _cells.Count;
        }

        private static float DistanceSqToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            float t = len2 < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            return (p - (a + ab * t)).sqrMagnitude;
        }
    }
}
