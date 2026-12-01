using Noryangjin.Character;
using Noryangjin.Core;
using Noryangjin.Terrain;
using UnityEngine;

namespace Noryangjin.Weapon
{
    public class BrickProjectile : MonoBehaviour
    {
        public static int ActiveCount { get; private set; }

        public static event System.Action<BrickWeapon, Vector2, Vector2, float, Collider2D> Thrown;

        private bool _visualOnly;
        private BrickWeapon _data;
        private Collider2D _thrower;

        private Vector2 _pos;
        private Vector2 _prevPos;
        private Vector2 _vel;
        private Vector2 _accel;
        private float _accumulator;
        private int _stepsLeft;

        public static BrickProjectile Spawn(BrickWeapon data, Vector2 pos, Vector2 velocity, float wind, Collider2D thrower)
        {
            BrickProjectile b = Create(data, pos, velocity, wind, thrower, false);
            Thrown?.Invoke(data, pos, velocity, wind, thrower);
            return b;
        }

        public static BrickProjectile SpawnVisual(BrickWeapon data, Vector2 pos, Vector2 velocity, float wind, Collider2D thrower) =>
            Create(data, pos, velocity, wind, thrower, true);

        private static BrickProjectile Create(BrickWeapon data, Vector2 pos, Vector2 velocity, float wind, Collider2D thrower, bool visualOnly)
        {
            var go = new GameObject("Brick");
            go.transform.position = pos;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = data.ProjectileSprite;
            sr.sortingOrder = 20;

            var b = go.AddComponent<BrickProjectile>();
            b._visualOnly = visualOnly;
            if (!visualOnly) ActiveCount++;
            b._data = data;
            b._thrower = thrower;
            b._pos = b._prevPos = pos;
            b._vel = velocity;
            b._accel = ProjectileSim.Acceleration(data.GravityScale, wind * data.WindFactor);
            b._stepsLeft = Mathf.RoundToInt(8f / ProjectileSim.Dt);

            var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            if (follow != null) follow.Target = go.transform;
            return b;
        }

        private void OnDestroy()
        {
            if (!_visualOnly) ActiveCount--;
        }

        private void Update()
        {
            _accumulator += Time.deltaTime;
            while (_accumulator >= ProjectileSim.Dt)
            {
                _accumulator -= ProjectileSim.Dt;
                _prevPos = _pos;

                if (ProjectileSim.StepUntilHit(ref _pos, ref _vel, _accel, _data.Radius, _thrower, out RaycastHit2D hit))
                {
                    Impact(hit);
                    return;
                }

                _stepsLeft--;
                if (_stepsLeft <= 0 || _pos.y < -5f)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            transform.position = Vector2.Lerp(_prevPos, _pos, _accumulator / ProjectileSim.Dt);
            transform.Rotate(0f, 0f, -_vel.x * 300f * Time.deltaTime);
        }

        private void Impact(RaycastHit2D hit)
        {
            transform.position = _pos;
            if (!_visualOnly)
            {
                var target = hit.collider != null ? hit.collider.GetComponentInParent<CharacterHealth>() : null;
                if (target != null)
                {
                    Vector2 dir = _vel.sqrMagnitude > 0.01f ? _vel.normalized : Vector2.up;
                    Combat.Hit(target, _data.Damage, (dir + Vector2.up * 0.4f).normalized * _data.Knockback);
                    Fx.Burst(hit.point, 8, 5f, new Color(1f, 1f, 0.7f), new Color(1f, 0.6f, 0.2f));
                }
                else if (TerrainManager.Instance != null && _data.TerrainRadius > 0f)
                {
                    TerrainManager.Instance.Explode(hit.point - hit.normal * 0.2f, _data.TerrainRadius);
                }
                Fx.Burst(hit.point, 6, 4f, new Color(0.7f, 0.3f, 0.2f), new Color(0.45f, 0.2f, 0.15f));
            }
            Destroy(gameObject);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveCount = 0;
            Thrown = null;
        }
    }
}
