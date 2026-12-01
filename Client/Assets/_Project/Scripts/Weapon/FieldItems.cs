using System;
using System.Collections.Generic;
using Noryangjin.Core;
using Noryangjin.Network;
using Noryangjin.Terrain;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Noryangjin.Weapon
{
    public class FieldItems : MonoBehaviour
    {
        public static FieldItems Instance { get; private set; }

        [SerializeField] private Sprite _mineSprite;
        [SerializeField] private Sprite _crateSprite;
        [SerializeField] private Sprite _parachuteSprite;

        [Header("보급 상자")]
        [Tooltip("이 턴부터 상자가 떨어짐")]
        [SerializeField] private int _firstDropTurn = 2;
        [Tooltip("턴 시작마다 상자 떨어질 확률")]
        [SerializeField, Range(0f, 1f)] private float _dropChance = 0.5f;
        [Tooltip("맵에 동시에 있을 수 있는 상자 수")]
        [SerializeField] private int _maxCrates = 2;
        [Tooltip("상자 먹으면 회복하는 체력")]
        [SerializeField] private int _healAmount = 30;
        [SerializeField] private float _pickupRadius = 1.4f;

        [Header("지뢰")]
        [Tooltip("이 거리 안에 캐릭 들어오면 발동")]
        [SerializeField] private float _mineTriggerRadius = 2.0f;
        [Tooltip("발동하고 터지기까지 시간 (초)")]
        [SerializeField] private float _mineFuse = 1.5f;
        [SerializeField] private float _mineTerrainRadius = 3.0f;
        [SerializeField] private float _mineDamageRadius = 5.0f;
        [SerializeField] private int _mineMaxDamage = 40;
        [SerializeField] private float _mineKnockback = 14f;

        public static event Action<FieldItem> Spawned;
        public static event Action<int> Removed;
        public static event Action<int> Triggered;

        private readonly Dictionary<int, FieldItem> _items = new();
        private int _nextId = 1;

        public Sprite MineSprite => _mineSprite;
        public Sprite CrateSprite => _crateSprite;
        public Sprite ParachuteSprite => _parachuteSprite;
        public int HealAmount => _healAmount;
        public float PickupRadius => _pickupRadius;
        public float MineTriggerRadius => _mineTriggerRadius;
        public float MineFuse => _mineFuse;
        public float MineTerrainRadius => _mineTerrainRadius;
        public float MineDamageRadius => _mineDamageRadius;
        public int MineMaxDamage => _mineMaxDamage;
        public float MineKnockback => _mineKnockback;

        private void Awake() => Instance = this;

        private void Start()
        {
            if (TurnManager.Instance != null) TurnManager.Instance.TurnStarted += OnTurnStarted;
            if (TerrainManager.Instance != null) TerrainManager.Instance.Exploded += OnExploded;
        }

        private void OnDestroy()
        {
            if (TurnManager.Instance != null) TurnManager.Instance.TurnStarted -= OnTurnStarted;
            if (TerrainManager.Instance != null) TerrainManager.Instance.Exploded -= OnExploded;
            if (Instance == this) Instance = null;
        }

        public FieldItem SpawnMine(Vector2 pos)
        {
            if (!NetSession.IsAuthority) return null;
            return Spawn(FieldItemKind.Mine, pos);
        }

        private FieldItem Spawn(FieldItemKind kind, Vector2 pos)
        {
            FieldItem item = FieldItem.Create(this, kind, _nextId++, pos, false);
            _items[item.Id] = item;
            Spawned?.Invoke(item);
            return item;
        }

        public void SpawnVisual(FieldItemKind kind, int id, Vector2 pos)
        {
            if (_items.ContainsKey(id)) return;
            _items[id] = FieldItem.Create(this, kind, id, pos, true);
        }

        public void Remove(FieldItem item)
        {
            if (item == null) return;
            _items.Remove(item.Id);
            Removed?.Invoke(item.Id);
            Destroy(item.gameObject);
        }

        public void RemoveVisual(int id)
        {
            if (!_items.TryGetValue(id, out FieldItem item)) return;
            _items.Remove(id);
            if (item != null) Destroy(item.gameObject);
        }

        public void TriggerVisual(int id)
        {
            if (_items.TryGetValue(id, out FieldItem item) && item != null) item.Trigger(_mineFuse);
        }

        public void NotifyTriggered(FieldItem item) => Triggered?.Invoke(item.Id);

        private void OnTurnStarted()
        {
            if (!NetSession.IsAuthority || TurnManager.Instance == null) return;
            if (TurnManager.Instance.TurnNumber < _firstDropTurn || Random.value > _dropChance) return;

            int crates = 0;
            foreach (FieldItem it in _items.Values)
                if (it != null && it.Kind == FieldItemKind.Crate) crates++;
            if (crates >= _maxCrates) return;

            TerrainManager terrain = TerrainManager.Instance;
            if (terrain == null) return;
            int width = terrain.Tilemap.cellBounds.xMax;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                int x = Random.Range(6, Mathf.Max(7, width - 6));
                if (!HasGround(terrain, x)) continue;
                Spawn(FieldItemKind.Crate, new Vector2(x + 0.5f, StageGenerator.MapHeight + 2f));
                return;
            }
        }

        private static bool HasGround(TerrainManager terrain, int x)
        {
            for (int y = 0; y < StageGenerator.MapHeight; y++)
                if (terrain.IsSolid(new Vector2(x + 0.5f, y + 0.5f))) return true;
            return false;
        }

        private void OnExploded(Vector2 pos, float radius, int removed)
        {
            if (!NetSession.IsAuthority) return;
            var hit = new List<FieldItem>();
            foreach (FieldItem it in _items.Values)
                if (it != null && Vector2.Distance(it.Position, pos) <= radius + 1.2f) hit.Add(it);

            foreach (FieldItem it in hit)
            {
                if (it.Kind == FieldItemKind.Mine) it.Trigger(0.25f);
                else Remove(it);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Spawned = null;
            Removed = null;
            Triggered = null;
        }
    }
}
