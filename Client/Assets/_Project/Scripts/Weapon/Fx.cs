using UnityEngine;

namespace Noryangjin.Weapon
{
    public interface IFxReplicator
    {
        void Line(Vector2 from, Vector2 to, Color color, float thickness, float duration);
        void Burst(Vector2 pos, int count, float speed, Color a, Color b);
    }

    public static class Fx
    {
        public static IFxReplicator Replicator { get; set; }

        private static Sprite _pixel;

        private static Sprite Pixel
        {
            get
            {
                if (_pixel == null)
                    _pixel = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0f, 0.5f), 4f);
                return _pixel;
            }
        }

        public static void Line(Vector2 from, Vector2 to, Color color, float thickness = 0.15f, float duration = 0.08f)
        {
            LineLocal(from, to, color, thickness, duration);
            Replicator?.Line(from, to, color, thickness, duration);
        }

        public static void LineLocal(Vector2 from, Vector2 to, Color color, float thickness, float duration)
        {
            Vector2 d = to - from;
            var go = new GameObject("FxLine");
            go.transform.position = from;
            go.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            go.transform.localScale = new Vector3(d.magnitude, thickness, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Pixel;
            sr.color = color;
            sr.sortingOrder = 40;
            Object.Destroy(go, duration);
        }

        public static void Arc(Vector2 center, Vector2 dir, float radius, float halfAngle, Color color)
        {
            const int segments = 5;
            float baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            Vector2 prev = center + Rotate(Vector2.right, baseAngle - halfAngle) * radius;
            for (int i = 1; i <= segments; i++)
            {
                float a = baseAngle - halfAngle + 2f * halfAngle * i / segments;
                Vector2 p = center + Rotate(Vector2.right, a) * radius;
                Line(prev, p, color, 0.2f, 0.12f);
                prev = p;
            }
        }

        public static void Burst(Vector2 pos, int count, float speed, Color a, Color b)
        {
            BurstLocal(pos, count, speed, a, b);
            Replicator?.Burst(pos, count, speed, a, b);
        }

        public static void BurstLocal(Vector2 pos, int count, float speed, Color a, Color b)
        {
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("FxSpark");
                go.transform.position = pos;
                float s = Random.Range(0.25f, 0.5f);
                go.transform.localScale = new Vector3(s, s, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = Pixel;
                sr.color = Color.Lerp(a, b, Random.value);
                sr.sortingOrder = 41;
                var rb = go.AddComponent<Rigidbody2D>();
                rb.gravityScale = 1.5f;
                rb.linearVelocity = Random.insideUnitCircle.normalized * Random.Range(speed * 0.4f, speed);
                Object.Destroy(go, Random.Range(0.3f, 0.6f));
            }
        }

        public static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Replicator = null;
    }
}
