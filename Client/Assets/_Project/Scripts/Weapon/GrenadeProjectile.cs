using Noryangjin.Core;
using UnityEngine;

namespace Noryangjin.Weapon
{
    public class GrenadeProjectile : MonoBehaviour
    {
        public static int ActiveCount { get; private set; }

        public static event System.Action<GrenadeWeapon, Vector2, Vector2, float, Collider2D> Thrown;

        private bool _visualOnly;
        private GrenadeWeapon _data;
        private Collider2D _thrower;
        private SpriteRenderer _sr;

        private Vector2 _pos;
        private Vector2 _prevPos;
        private Vector2 _vel;
        private Vector2 _accel;
        private float _accumulator;
        private int _stepsLeft;
        private bool _resting;

        public static GrenadeProjectile Spawn(GrenadeWeapon data, Vector2 pos, Vector2 velocity, float wind, Collider2D thrower)
        {
            GrenadeProjectile g = Create(data, pos, velocity, wind, thrower, false);
            Thrown?.Invoke(data, pos, velocity, wind, thrower);
            return g;
        }

        public static GrenadeProjectile SpawnVisual(GrenadeWeapon data, Vector2 pos, Vector2 velocity, float wind, Collider2D thrower) =>
            Create(data, pos, velocity, wind, thrower, true);

        private static GrenadeProjectile Create(GrenadeWeapon data, Vector2 pos, Vector2 velocity, float wind, Collider2D thrower, bool visualOnly)
        {
            var go = new GameObject("Grenade");
            go.transform.position = pos;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = data.ProjectileSprite;
            sr.sortingOrder = 20;

            var g = go.AddComponent<GrenadeProjectile>();
            g._visualOnly = visualOnly;
            if (!visualOnly) ActiveCount++;
            g._data = data;
            g._thrower = thrower;
            g._sr = sr;
            g._pos = g._prevPos = pos;
            g._vel = velocity;
            g._accel = ProjectileSim.Acceleration(data.GravityScale, wind * data.WindFactor);
            g._stepsLeft = Mathf.RoundToInt(data.Fuse / ProjectileSim.Dt);

            var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            if (follow != null) follow.Target = go.transform;
            return g;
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
                SimulateStep();
                _stepsLeft--;

                if (_stepsLeft <= 0)
                {
                    if (!_visualOnly)
                        Combat.Explode(_pos, _data.TerrainRadius, _data.DamageRadius, _data.MaxDamage, _data.Knockback);
                    Destroy(gameObject);
                    return;
                }
                if (_pos.y < -5f)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            transform.position = Vector2.Lerp(_prevPos, _pos, _accumulator / ProjectileSim.Dt);
            transform.Rotate(0f, 0f, -_vel.x * 400f * Time.deltaTime);

            if (_stepsLeft * ProjectileSim.Dt < 1f && _sr != null)
                _sr.color = (_stepsLeft / 5) % 2 == 0 ? Color.white : new Color(1f, 0.4f, 0.4f);
        }

        private void SimulateStep()
        {
            if (_resting)
            {
                if (ProjectileSim.IsGrounded(_pos, _data.Radius, _thrower)) return;
                _resting = false;
            }

            bool hit = ProjectileSim.Step(ref _pos, ref _vel, _accel, _data.Radius, _data.Bounciness, _thrower, out _);
            if (hit && _vel.magnitude < _data.RestSpeed && ProjectileSim.IsGrounded(_pos, _data.Radius, _thrower))
            {
                _vel = Vector2.zero;
                _resting = true;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveCount = 0;
            Thrown = null;
        }
    }
}
