using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Noryangjin.Terrain
{
    public static class SpawnPlanner
    {
        public readonly struct Candidate
        {
            public readonly int X;
            public readonly int SurfaceY;
            public Candidate(int x, int surfaceY) { X = x; SurfaceY = surfaceY; }
        }

        public static List<Candidate> FindCandidates(Tilemap tilemap, int footWidth, int edgeMargin)
        {
            BoundsInt b = tilemap.cellBounds;
            int w = b.size.x, h = b.size.y;
            var result = new List<Candidate>();
            if (w <= 0 || h <= 0) return result;

            TileBase[] tiles = tilemap.GetTilesBlock(b);

            var surface = new int[w];
            for (int x = 0; x < w; x++)
            {
                surface[x] = -1;
                for (int y = h - 1; y >= 0; y--)
                {
                    if (tiles[y * w + x] == null) continue;
                    surface[x] = y + 1;
                    break;
                }
            }

            for (int x = edgeMargin; x + footWidth - 1 < w - edgeMargin; x++)
            {
                int s = surface[x];
                if (s < 0) continue;
                bool flat = true;
                for (int k = 1; k < footWidth && flat; k++) flat = surface[x + k] == s;
                if (flat) result.Add(new Candidate(b.xMin + x, b.yMin + s));
            }
            return result;
        }

        public static List<int> Place(IReadOnlyList<Candidate> candidates, int count, out int bestDistance)
        {
            bestDistance = 0;
            var best = new List<int>();
            if (candidates.Count == 0 || count <= 0) return best;

            if (count == 1 || candidates.Count < count)
            {
                for (int i = 0; i < count; i++)
                    best.Add(Mathf.Clamp(Mathf.RoundToInt(i * (candidates.Count - 1) / Mathf.Max(1f, count - 1)), 0, candidates.Count - 1));
                return best;
            }

            int lo = 1;
            int hi = candidates[candidates.Count - 1].X - candidates[0].X;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                List<int> picked = Greedy(candidates, mid, count);
                if (picked != null)
                {
                    bestDistance = mid;
                    best = picked;
                    lo = mid + 1;
                }
                else
                {
                    hi = mid - 1;
                }
            }
            return best;
        }

        public static List<int> PlaceRandom(IReadOnlyList<Candidate> candidates, int count, int minGap,
                                            System.Random rng, out int usedGap)
        {
            usedGap = 0;
            var picked = new List<int>();
            if (candidates.Count == 0 || count <= 0) return picked;

            var order = new int[candidates.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }

            for (int gap = Mathf.Max(1, minGap); gap >= 1; gap--)
            {
                picked.Clear();
                foreach (int idx in order)
                {
                    if (picked.Count >= count) break;
                    bool farEnough = true;
                    foreach (int p in picked)
                    {
                        if (Mathf.Abs(candidates[p].X - candidates[idx].X) < gap) { farEnough = false; break; }
                    }
                    if (farEnough) picked.Add(idx);
                }
                if (picked.Count >= count) { usedGap = gap; return picked; }
            }
            return picked;
        }

        private static List<int> Greedy(IReadOnlyList<Candidate> c, int d, int count)
        {
            var picked = new List<int> { 0 };
            int lastX = c[0].X;
            for (int i = 1; i < c.Count && picked.Count < count; i++)
            {
                if (c[i].X - lastX < d) continue;
                picked.Add(i);
                lastX = c[i].X;
            }
            return picked.Count >= count ? picked : null;
        }
    }
}
