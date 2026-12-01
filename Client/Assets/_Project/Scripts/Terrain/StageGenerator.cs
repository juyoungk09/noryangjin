using UnityEngine;
using UnityEngine.Tilemaps;

namespace Noryangjin.Terrain
{
    public static class StageGenerator
    {
        public const int MapWidth = 100;
        public const int MapHeight = 37;
        public const int MinGround = 11;
        public const int MaxGround = 29;
        private const float Roughness = 0.55f;
        private const int ExtraDepth = 5;

        public sealed class Layout
        {
            public int Width;
            public int Height;
            public bool[,] Solid;
            public bool[,] Anchor;
        }

        private readonly struct Hill
        {
            public readonly float At, Height, Width;
            public Hill(float at, float height, float width) { At = at; Height = height; Width = width; }
        }

        private readonly struct Pit
        {
            public readonly float At;
            public readonly int HalfWidth;
            public Pit(float at, int halfWidth) { At = at; HalfWidth = halfWidth; }
        }

        private readonly struct Plateau
        {
            public readonly float At;
            public readonly int HalfWidth, Height;
            public Plateau(float at, int halfWidth, int height) { At = at; HalfWidth = halfWidth; Height = height; }
        }

        private readonly struct Bridge
        {
            public readonly float At;
            public readonly int HalfSpan, GapHalf, Thickness;
            public Bridge(float at, int halfSpan, int gapHalf, int thickness) { At = at; HalfSpan = halfSpan; GapHalf = gapHalf; Thickness = thickness; }
        }

        private readonly struct Island
        {
            public readonly float At;
            public readonly int Y, Width, Thickness;
            public Island(float at, int y, int width, int thickness) { At = at; Y = y; Width = width; Thickness = thickness; }
        }

        private sealed class Profile
        {
            public float Base = 9f;
            public float Noise = 3f;
            public int Terrace;
            public int Caves;
            public Hill[] Hills = System.Array.Empty<Hill>();
            public Pit[] Pits = System.Array.Empty<Pit>();
            public Plateau[] Plateaus = System.Array.Empty<Plateau>();
            public Bridge[] Bridges = System.Array.Empty<Bridge>();
            public Island[] Islands = System.Array.Empty<Island>();
        }

        private static Profile GetProfile(string regionId)
        {
            switch (regionId)
            {
                case "suwon":
                    return new Profile
                    {
                        Base = 9f, Noise = 1.5f, Terrace = 3, Caves = 3,
                        Hills = new[] { new Hill(0.15f, 10f, 0.05f), new Hill(0.85f, 10f, 0.05f), new Hill(0.5f, 6f, 0.12f) },
                    };
                case "daejeon":
                    return new Profile
                    {
                        Base = 9f, Noise = 2f, Caves = 3,
                        Hills = new[] { new Hill(0.5f, 3f, 0.2f) },
                        Plateaus = new[] { new Plateau(0.27f, 7, 7), new Plateau(0.73f, 7, 7) },
                    };
                case "gwangju":
                    return new Profile
                    {
                        Base = 8f, Noise = 3f, Caves = 4,
                        Hills = new[] { new Hill(0.5f, 14f, 0.13f), new Hill(0.18f, 3f, 0.06f), new Hill(0.82f, 3f, 0.06f) },
                    };
                case "busan":
                    return new Profile
                    {
                        Base = 9f, Noise = 2f, Caves = 1,
                        Hills = new[] { new Hill(0.2f, 5f, 0.1f), new Hill(0.8f, 5f, 0.1f) },
                        Pits = new[] { new Pit(0.5f, 9) },
                        Bridges = new[] { new Bridge(0.5f, 10, 1, 2) },
                    };
                default:
                    return new Profile
                    {
                        Base = 9f, Noise = 3f, Caves = 3,
                        Hills = new[] { new Hill(0.25f, 5f, 0.08f), new Hill(0.5f, 8f, 0.1f), new Hill(0.75f, 5f, 0.08f) },
                        Pits = new[] { new Pit(0.37f, 3), new Pit(0.63f, 3) },
                        Bridges = new[] { new Bridge(0.37f, 4, -1, 1), new Bridge(0.63f, 4, -1, 1) },
                    };
            }
        }

        public static Layout Generate(string regionId)
        {
            Profile p = GetProfile(regionId);
            var rng = new System.Random(StableSeed(regionId));
            int w = MapWidth, h = MapHeight;
            var layout = new Layout { Width = w, Height = h, Solid = new bool[w, h], Anchor = new bool[w, h] };

            int[] heights = Heights(p, rng, w);
            for (int x = 0; x < w; x++)
                for (int y = 0; y < heights[x]; y++)
                    layout.Solid[x, y] = true;

            CarveCaves(layout, heights, p.Caves, rng);
            AddBridges(layout, heights, p.Bridges);
            AddIslands(layout, p.Islands);
            return layout;
        }

        private static int[] Heights(Profile p, System.Random rng, int width)
        {
            int n = 1;
            while (n < width - 1) n <<= 1;
            var noise = new float[n + 1];
            Displace(noise, 0, n, p.Noise, rng);

            var result = new int[width];
            for (int x = 0; x < width; x++)
            {
                float t = x / (float)(width - 1);
                float hgt = p.Base + ExtraDepth + noise[x];
                foreach (Hill hill in p.Hills) hgt += hill.Height * Gauss(t, hill.At, hill.Width);
                int v = Mathf.Clamp(Mathf.RoundToInt(hgt), MinGround, MaxGround);
                if (p.Terrace > 1) v = Mathf.Clamp(Mathf.RoundToInt(v / (float)p.Terrace) * p.Terrace, MinGround, MaxGround);
                result[x] = v;
            }

            foreach (Plateau pl in p.Plateaus)
            {
                int c = Mathf.RoundToInt(pl.At * (width - 1));
                int top = Mathf.Clamp(Mathf.RoundToInt(p.Base) + ExtraDepth + pl.Height, MinGround, MaxGround);
                for (int x = Mathf.Max(0, c - pl.HalfWidth); x <= Mathf.Min(width - 1, c + pl.HalfWidth); x++)
                    result[x] = Mathf.Max(result[x], top);
            }

            foreach (Pit pit in p.Pits)
            {
                int c = Mathf.RoundToInt(pit.At * (width - 1));
                for (int x = Mathf.Max(0, c - pit.HalfWidth); x <= Mathf.Min(width - 1, c + pit.HalfWidth); x++)
                    result[x] = 0;
            }
            return result;
        }

        private static void CarveCaves(Layout layout, int[] heights, int count, System.Random rng)
        {
            for (int i = 0; i < count; i++)
            {
                int cx = 8 + rng.Next(layout.Width - 16);
                if (heights[cx] < 9 + ExtraDepth) continue;
                int cy = 3 + ExtraDepth + rng.Next(Mathf.Max(1, heights[cx] - 7 - ExtraDepth));
                int halfLen = 4 + rng.Next(4);
                float radius = 1.6f;

                for (int x = cx - halfLen - 2; x <= cx + halfLen + 2; x++)
                for (int y = cy - 3; y <= cy + 3; y++)
                {
                    if (x < 0 || x >= layout.Width || y < 2 || y >= layout.Height) continue;
                    float dx = Mathf.Max(0f, Mathf.Abs(x - cx) - halfLen);
                    float dy = y - cy;
                    if (dx * dx + dy * dy <= radius * radius) layout.Solid[x, y] = false;
                }
            }
        }

        private static void AddBridges(Layout layout, int[] heights, Bridge[] bridges)
        {
            foreach (Bridge b in bridges)
            {
                int c = Mathf.RoundToInt(b.At * (layout.Width - 1));
                int left = Mathf.Max(0, c - b.HalfSpan);
                int right = Mathf.Min(layout.Width - 1, c + b.HalfSpan);
                int top = Mathf.Min(heights[left], heights[right]);
                if (top <= b.Thickness) continue;

                for (int x = left; x <= right; x++)
                {
                    if (b.GapHalf >= 0 && Mathf.Abs(x - c) <= b.GapHalf) continue;
                    for (int y = top - b.Thickness; y < top; y++)
                        if (y >= 0 && y < layout.Height) layout.Solid[x, y] = true;
                }
            }
        }

        private static void AddIslands(Layout layout, Island[] islands)
        {
            foreach (Island isl in islands)
            {
                int c = Mathf.RoundToInt(isl.At * (layout.Width - 1));
                int from = c - isl.Width / 2;
                for (int x = from; x < from + isl.Width; x++)
                for (int y = isl.Y; y < isl.Y + isl.Thickness; y++)
                {
                    if (x < 0 || x >= layout.Width || y < 0 || y >= layout.Height) continue;
                    layout.Solid[x, y] = true;
                }

                for (int x = c - 1; x <= c; x++)
                    if (x >= 0 && x < layout.Width && isl.Y >= 0 && isl.Y < layout.Height)
                        layout.Anchor[x, isl.Y] = true;
            }
        }

        public static void Paint(Tilemap tilemap, Layout layout, TileBase top, TileBase fill, TileBase anchor)
        {
            tilemap.ClearAllTiles();
            int count = 0;
            for (int x = 0; x < layout.Width; x++)
                for (int y = 0; y < layout.Height; y++)
                    if (layout.Solid[x, y]) count++;

            var positions = new Vector3Int[count];
            var tiles = new TileBase[count];
            int i = 0;
            for (int x = 0; x < layout.Width; x++)
            {
                for (int y = 0; y < layout.Height; y++)
                {
                    if (!layout.Solid[x, y]) continue;
                    bool exposed = y + 1 >= layout.Height || !layout.Solid[x, y + 1];
                    positions[i] = new Vector3Int(x, y, 0);
                    tiles[i] = layout.Anchor[x, y] && anchor != null ? anchor : exposed ? top : fill;
                    i++;
                }
            }
            tilemap.SetTiles(positions, tiles);
            tilemap.CompressBounds();
        }

        private static void Displace(float[] h, int left, int right, float amplitude, System.Random rng)
        {
            if (right - left < 2) return;
            int mid = (left + right) / 2;
            h[mid] = (h[left] + h[right]) * 0.5f + (float)(rng.NextDouble() * 2 - 1) * amplitude;
            Displace(h, left, mid, amplitude * Roughness, rng);
            Displace(h, mid, right, amplitude * Roughness, rng);
        }

        private static float Gauss(float t, float center, float width)
        {
            float d = (t - center) / width;
            return Mathf.Exp(-d * d);
        }

        private static int StableSeed(string s)
        {
            int hash = 17;
            foreach (char ch in s) hash = hash * 31 + ch;
            return hash;
        }
    }
}
