using Noryangjin.Character;
using Noryangjin.Core;
using Noryangjin.Terrain;
using UnityEngine;

namespace Noryangjin.Weapon
{
    public enum FieldItemKind
    {
        Mine = 1,
        Crate = 2,
    }

    public class FieldItem : MonoBehaviour
    {
        public static int ActiveFuseCount { get; private set; }

        public int Id { get; private set; }
        public FieldItemKind Kind { get; private set; }
        public Vector2 Position => _pos;
        public bool IsTriggered => _triggered;

        private FieldItems _owner;
        private bool _visualOnly;
        private SpriteRenderer _sr;
        private SpriteRenderer _chute;
        private float _halfHeight;

        private Vector2 _pos;
        private float _vy;
        private int _plantedTurn;
        private float _age;
        private bool _armed;
        private bool _triggered;
        private float _fuse;

        public static FieldItem Create(FieldItems owner, FieldItemKind kind, int id, Vector2 pos, bool visualOnly)
        {
            var go = new GameObject(kind == FieldItemKind.Mine ? "Mine" : "Crate");
            var item = go.AddComponent<FieldItem>();
            item._owner = owner;
            item.Kind = kind;
            item.Id = id;
            item._pos = pos;
            item._visualOnly = visualOnly;
            item._plantedTurn = TurnManager.Instance != null ? TurnManager.Instance.TurnNumber : 0;

            item._sr = go.AddComponent<SpriteRenderer>();
            item._sr.sprite = kind == FieldItemKind.Mine ? owner.MineSprite : owner.CrateSprite;
            item._sr.sortingOrder = 15;
            item._halfHeight = item._sr.sprite != null ? item._sr.sprite.bounds.extents.y : 0.5f;

            if (kind == FieldItemKind.Crate && owner.ParachuteSprite != null)
            {
                var chuteGo = new GameObject("Parachute");
                chuteGo.transform.SetParent(go.transform, false);
                chuteGo.transform.localPosition = new Vector3(0f, item._halfHeight * 2f + 0.5f, 0f);
                item._chute = chuteGo.AddComponent<SpriteRenderer>();
                item._chute.sprite = owner.ParachuteSprite;
                item._chute.sortingOrder = 14;
            }

            item.UpdateTransform();
            return item;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            bool falling = Fall(dt);
            if (_chute != null) _chute.enabled = falling;
            UpdateTransform();

            if (_pos.y < -5f)
            {
                if (_visualOnly) Destroy(gameObject);
                else _owner.Remove(this);
                return;
            }

            if (Kind == FieldItemKind.Mine) UpdateMineVisual();
            if (_visualOnly) return;

            if (Kind == FieldItemKind.Crate) UpdateCrate();
            else UpdateMine(dt);
        }

        private bool Fall(float dt)
        {
            TerrainManager terrain = TerrainManager.Instance;
            if (terrain == null) return false;

            if (terrain.IsSolid(new Vector2(_pos.x, _pos.y - 0.05f)))
            {
                _vy = 0f;
                return false;
            }

            float maxFall = Kind == FieldItemKind.Crate ? 3f : 20f;
            _vy = Mathf.Max(_vy - 30f * dt, -maxFall);
            float next = _pos.y + _vy * dt;
            if (terrain.IsSolid(new Vector2(_pos.x, next)))
            {
                _pos.y = Mathf.Floor(next) + 1f;
                _vy = 0f;
                return false;
            }
            _pos.y = next;
            return true;
        }

        private void UpdateTransform() => transform.position = new Vector3(_pos.x, _pos.y + _halfHeight, 0f);

        private Vector2 Center => new Vector2(_pos.x, _pos.y + _halfHeight);

        private void UpdateCrate()
        {
            foreach (CharacterHealth h in CharacterHealth.All)
            {
                if (h.IsDead || Vector2.Distance(h.Center, Center) > _owner.PickupRadius) continue;
                h.Heal(_owner.HealAmount);
                Fx.Burst(Center, 10, 4f, new Color(0.5f, 1f, 0.5f), new Color(0.2f, 0.8f, 0.3f));
                _owner.Remove(this);
                return;
            }
        }

        private void UpdateMine(float dt)
        {
            if (!_armed)
            {
                _armed = TurnManager.Instance != null ? TurnManager.Instance.TurnNumber != _plantedTurn : _age > 2f;
                if (!_armed) return;
            }

            if (!_triggered)
            {
                foreach (CharacterHealth h in CharacterHealth.All)
                {
                    if (h.IsDead || Vector2.Distance(h.Center, Center) > _owner.MineTriggerRadius) continue;
                    Trigger(_owner.MineFuse);
                    break;
                }
                return;
            }

            _fuse -= dt;
            if (_fuse > 0f) return;
            _owner.Remove(this);
            Combat.Explode(Center, _owner.MineTerrainRadius, _owner.MineDamageRadius, _owner.MineMaxDamage, _owner.MineKnockback);
        }

        public void Trigger(float fuse)
        {
            if (_triggered)
            {
                _fuse = Mathf.Min(_fuse, fuse);
                return;
            }
            _triggered = true;
            _fuse = fuse;
            if (!_visualOnly)
            {
                ActiveFuseCount++;
                _owner.NotifyTriggered(this);
            }
        }

        private void UpdateMineVisual()
        {
            if (_sr == null) return;
            if (_triggered) _sr.color = (int)(Time.time * 12f) % 2 == 0 ? Color.white : new Color(1f, 0.3f, 0.3f);
            else if (_armed || _visualOnly) _sr.color = (int)(Time.time * 2f) % 2 == 0 ? Color.white : new Color(1f, 0.75f, 0.75f);
            else _sr.color = new Color(1f, 1f, 1f, 0.6f);
        }

        private void OnDestroy()
        {
            if (_triggered && !_visualOnly) ActiveFuseCount--;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => ActiveFuseCount = 0;
    }
}
