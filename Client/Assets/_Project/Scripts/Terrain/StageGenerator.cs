using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Noryangjin.Terrain
{
    public static class StageGenerator
    {
        public const int MapWidth = 180;
        public const int MinGround = 10;
        public const int MaxGround = 22;
        private const float CenterHill = 8f;
        private const float SideHill = 3f;
        private const float NoiseAmplitude = 3.5f;
        private const float Roughness = 0.55f;
        private const int SpawnFlatHalf = 4;

        public static int[] Generate(string regionId)
        {
            int[] spawnCols = { Mathf.RoundToInt(MapWidth * 0.12f), Mathf.RoundToInt(MapWidth * 0.88f) };
            return GenerateHeights(MapWidth, StableSeed(regionId), spawnCols);
        }

        public static void Paint(Tilemap tilemap, int[] heights, TileBase top, TileBase fill)
        {
            tilemap.ClearAllTiles();
            int count = 0;
            foreach (int h in heights) count += h;

            var positions = new Vector3Int[count];
            var tiles = new TileBase[count];
            int i = 0;
            for (int x = 0; x < heights.Length; x++)
            {
                for (int y = 0; y < heights[x]; y++)
                {
                    positions[i] = new Vector3Int(x, y, 0);
                    tiles[i] = y == heights[x] - 1 ? top : fill;
                    i++;
                }
            }
            tilemap.SetTiles(positions, tiles);
            tilemap.CompressBounds();
        }

        private static int[] GenerateHeights(int width, int seed, int[] spawnCols)
        {
            var rng = new System.Random(seed);
            int n = 1;
            while (n < width - 1) n <<= 1;

            var noise = new float[n + 1];
            Displace(noise, 0, n, NoiseAmplitude, rng);

            var result = new int[width];
            for (int x = 0; x < width; x++)
            {
                float t = x / (float)(width - 1);
                float center = CenterHill * Gauss(t, 0.5f, 0.13f);
                float sides = SideHill * (Gauss(t, 0.3f, 0.07f) + Gauss(t, 0.7f, 0.07f));
                float h = MinGround + 1f + center + sides + noise[x];
                result[x] = Mathf.Clamp(Mathf.RoundToInt(h), MinGround, MaxGround);
            }

            foreach (int c in spawnCols)
            {
                int from = Mathf.Max(0, c - SpawnFlatHalf), to = Mathf.Min(width - 1, c + SpawnFlatHalf);
                int flat = Mathf.RoundToInt((float)result.Skip(from).Take(to - from + 1).Average());
                for (int x = from; x <= to; x++) result[x] = flat;
            }
            return result;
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
