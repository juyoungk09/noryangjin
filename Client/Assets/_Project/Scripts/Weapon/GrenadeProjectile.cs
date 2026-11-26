using Noryangjin.Core;
using UnityEngine;

namespace Noryangjin.Weapon
{
    public class GrenadeProjectile : MonoBehaviour
    {
        public static int ActiveCount { get; private set; }

        private GrenadeWeapon _data;
        private float _fuse;
        private SpriteRenderer _sr;

        public static GrenadeProjectile Spawn(GrenadeWeapon data, Vector2 pos, Vector2 velocity, Collider2D thrower)
        {
            var go = new GameObject("Grenade");
            go.transform.position = pos;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = data.ProjectileSprite;
            sr.sortingOrder = 20;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = data.GravityScale;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.linearVelocity = velocity;
            rb.angularVelocity = -velocity.x * 40f;

            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.3f;
            col.sharedMaterial = new PhysicsMaterial2D("Grenade") { bounciness = data.Bounciness, friction = 0.6f };
            if (thrower != null) Physics2D.IgnoreCollision(col, thrower);

            var g = go.AddComponent<GrenadeProjectile>();
            g._data = data;
            g._fuse = data.Fuse;
            g._sr = sr;

            var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            if (follow != null) follow.Target = go.transform;
            return g;
        }

        private void OnEnable() => ActiveCount++;
        private void OnDisable() => ActiveCount--;

        private void Update()
        {
            _fuse -= Time.deltaTime;

            if (_fuse < 1f && _sr != null) _sr.color = (int)(_fuse * 10f) % 2 == 0 ? Color.white : new Color(1f, 0.4f, 0.4f);

            if (_fuse <= 0f)
            {
                Combat.Explode(transform.position, _data.TerrainRadius, _data.DamageRadius, _data.MaxDamage, _data.Knockback);
                Destroy(gameObject);
            }
            else if (transform.position.y < -5f)
            {
                Destroy(gameObject);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => ActiveCount = 0;
    }
}
