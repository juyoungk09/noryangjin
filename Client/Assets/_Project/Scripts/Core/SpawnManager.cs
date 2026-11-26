using System.Collections.Generic;
using System.Linq;
using Noryangjin.Character;
using Noryangjin.Terrain;
using UnityEngine;

namespace Noryangjin.Core
{
    public class SpawnManager : MonoBehaviour
    {
        public enum SpawnMode
        {
            Random,
            MaxSpread,
        }

        [SerializeField] private SpawnMode _mode = SpawnMode.Random;
        [Tooltip("캐릭끼리 최소 몇 칸 떨어질지 (Random 모드일 때만)")]
        [SerializeField] private int _minGap = 4;
        [Tooltip("0이면 매번 다르게 섬, 다른 숫자 넣으면 항상 같은 자리 (캡처용)")]
        [SerializeField] private int _seed = 0;
        [Tooltip("캐릭 하나 서려면 평평해야 하는 칸 수")]
        [SerializeField] private int _footWidth = 2;
        [Tooltip("맵 양 끝에서 빼는 칸 수 (시작하자마자 떨어지는 거 방지)")]
        [SerializeField] private int _edgeMargin = 4;
        [SerializeField] private bool _drawGizmos = true;

        private List<SpawnPlanner.Candidate> _candidates = new();
        private List<int> _picked = new();

        public List<Vector2> ComputePositions(int count)
        {
            var result = new List<Vector2>();
            if (TerrainManager.Instance == null)
            {
                Debug.LogWarning("[SpawnManager] TerrainManager가 없습니다.");
                return result;
            }

            _candidates = SpawnPlanner.FindCandidates(TerrainManager.Instance.Tilemap, _footWidth, _edgeMargin);

            int gap;
            if (_mode == SpawnMode.Random)
            {
                var rng = new System.Random(_seed != 0 ? _seed : System.Environment.TickCount);
                _picked = SpawnPlanner.PlaceRandom(_candidates, count, _minGap, rng, out gap);
            }
            else
            {
                _picked = SpawnPlanner.Place(_candidates, count, out gap);
            }

            foreach (int i in _picked)
                result.Add(new Vector2(_candidates[i].X + _footWidth * 0.5f, _candidates[i].SurfaceY + 0.05f));

            while (result.Count < count && result.Count > 0)
                result.Add(result[^1] + new Vector2(_footWidth, 2f));

            Debug.Log($"[SpawnManager] {_mode}: 후보 {_candidates.Count}곳 중 {count}명 배치, 최소 간격 {gap}칸 " +
                      $"(x = {string.Join(", ", result.Select(p => Mathf.FloorToInt(p.x)).OrderBy(x => x))})");
            return result;
        }

        [ContextMenu("씬 캐릭터 다시 배치")]
        public void PlaceSceneCharacters()
        {
            CharacterMovement[] characters = FindObjectsByType<CharacterMovement>(FindObjectsSortMode.None)
                .OrderBy(c => c.name).ToArray();
            List<Vector2> positions = ComputePositions(characters.Length);
            for (int i = 0; i < characters.Length && i < positions.Count; i++)
            {
                var rb = characters[i].GetComponent<Rigidbody2D>();
                if (rb != null) { rb.position = positions[i]; rb.linearVelocity = Vector2.zero; }
                characters[i].transform.position = positions[i];
            }
        }

        private void OnDrawGizmos()
        {
            if (!_drawGizmos || _candidates == null) return;
            Gizmos.color = new Color(0f, 1f, 0f, 0.6f);
            foreach (SpawnPlanner.Candidate c in _candidates)
                Gizmos.DrawLine(new Vector3(c.X + 0.5f, c.SurfaceY), new Vector3(c.X + 0.5f, c.SurfaceY + 0.6f));

            Gizmos.color = Color.red;
            foreach (int i in _picked)
            {
                if (i < 0 || i >= _candidates.Count) continue;
                SpawnPlanner.Candidate c = _candidates[i];
                Gizmos.DrawWireCube(new Vector3(c.X + _footWidth * 0.5f, c.SurfaceY + 1.5f), new Vector3(_footWidth, 3f, 0f));
            }
        }
    }
}
