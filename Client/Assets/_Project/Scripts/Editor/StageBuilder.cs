using System.Collections.Generic;
using System.Linq;
using Noryangjin.Character;
using Noryangjin.Core;
using Noryangjin.Terrain;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

namespace Noryangjin.EditorTools
{
    /// <summary>
    /// 메뉴: Noryangjin > 스테이지 만들기 > (도시)
    /// 지금 열린 씬에
    ///  - 가로 180칸 × 세로 약 34칸 맵에 언덕/골짜기 지형을 칠하고 (분할 정복: 중점 변위법)
    ///  - 도시 배경(하늘·건물)을 2배 크기로 카메라 뒤에 붙이고, 배경의 길바닥 = 골짜기 높이로 맞추고
    ///  - 카메라를 480×270 Pixel Perfect + 가로로 따라가기로 설정하고
    ///  - 캐릭터가 없으면 Soldier / Citizen 프리팹을 양쪽 끝 평지에 세운다.
    /// 같은 도시는 항상 같은 지형이 나온다. 다시 누르면 처음 상태로 되돌린다. Ctrl+Z로 취소 가능.
    /// </summary>
    public static class StageBuilder
    {
        // ---------------------------------------------------------------- 맵 설정
        public const int MapWidth = 180;        // 칸 (화면 3개)
        public const int RefWidth = 480;        // 화면 해상도 (px)
        public const int RefHeight = 270;
        private const int MinGround = 10;       // 골짜기 높이 (배경 길바닥 높이)
        private const int MaxGround = 22;       // 언덕 최대 높이
        private const float CenterHill = 8f;    // 가운데 큰 언덕 높이 (넘겨 쏘기용)
        private const float SideHill = 3f;      // 30% / 70% 지점 작은 언덕 높이
        private const float NoiseAmplitude = 3.5f; // 랜덤 굴곡 크기
        private const float Roughness = 0.55f;  // 단계마다 굴곡이 줄어드는 비율 (작을수록 완만)
        private const int SpawnFlatHalf = 4;    // 시작 자리 평지 반폭 (칸)

        private const string FarFolder = "Assets/_Project/Art/Sprites/Backgrounds/Far";
        private const string PrefabFolder = "Assets/_Project/Prefabs/Characters";
        private const string TopTileName = "ground_top";
        private const string FillTileName = "ground";
        private const int Ppu = PixelArtImporter.PixelsPerUnit;

        private static readonly Color UndergroundColor = new Color32(38, 38, 42, 255); // 파인 구멍 사이로 보이는 색

        [MenuItem("Noryangjin/스테이지 만들기/노량진", priority = 200)] private static void Noryangjin() => Build("noryangjin");
        [MenuItem("Noryangjin/스테이지 만들기/부산", priority = 201)] private static void Busan() => Build("busan");
        [MenuItem("Noryangjin/스테이지 만들기/대전", priority = 202)] private static void Daejeon() => Build("daejeon");
        [MenuItem("Noryangjin/스테이지 만들기/수원", priority = 203)] private static void Suwon() => Build("suwon");

        public static void Build(string city)
        {
            string farPath = $"{FarFolder}/{city}_far.png";
            Sprite farSprite = LoadBackground(farPath);
            if (farSprite == null)
            {
                EditorUtility.DisplayDialog("스테이지 만들기", $"배경을 찾을 수 없습니다: {farPath}", "확인");
                return;
            }

            List<TileBase> tiles = TerrainTileSetup.EnsureTiles();
            TileBase top = tiles.FirstOrDefault(t => t.name == TopTileName);
            TileBase fill = tiles.FirstOrDefault(t => t.name == FillTileName);
            if (top == null || fill == null)
            {
                EditorUtility.DisplayDialog("스테이지 만들기",
                    $"Art/Sprites/Terrain 에 {TopTileName}.png, {FillTileName}.png 가 필요합니다.", "확인");
                return;
            }

            float viewW = RefWidth / (float)Ppu;   // 60
            float viewH = RefHeight / (float)Ppu;  // 33.75
            int[] spawnCols = { Mathf.RoundToInt(MapWidth * 0.12f), Mathf.RoundToInt(MapWidth * 0.88f) };
            int[] heights = GenerateHeights(MapWidth, StableSeed(city), spawnCols);

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();

            // 1) 지형
            Tilemap tilemap = FindOrCreateTerrain();
            Undo.RegisterCompleteObjectUndo(tilemap, "Stage");
            tilemap.ClearAllTiles();
            for (int x = 0; x < heights.Length; x++)
                for (int y = 0; y < heights[x]; y++)
                    tilemap.SetTile(new Vector3Int(x, y, 0), y == heights[x] - 1 ? top : fill);
            tilemap.CompressBounds();

            var tmSo = new SerializedObject(tilemap.GetComponent<TerrainManager>());
            tmSo.FindProperty("_topTile").objectReferenceValue = top;
            tmSo.FindProperty("_fillTile").objectReferenceValue = fill;
            tmSo.ApplyModifiedProperties();

            // 2) 캐릭터
            Transform firstPlayer = PlaceCharacters(heights, spawnCols);

            // 3) 카메라 + 배경
            Camera cam = SetupCamera(viewW, viewH, firstPlayer);
            if (cam != null) SetupBackground(cam, farSprite, viewH);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(tilemap.gameObject.scene);
            Debug.Log($"[StageBuilder] '{city}' 스테이지: {MapWidth}×{Mathf.CeilToInt(viewH)}칸, 땅 높이 {heights.Min()}~{heights.Max()}칸");
        }

        // ---------------------------------------------------------------- 지형 생성 (분할 정복)

        /// <summary>
        /// 지형 높이 = 기본 모양(양쪽 낮고 가운데 언덕) + 랜덤 굴곡.
        /// 랜덤 굴곡은 중점 변위법(Midpoint Displacement, 분할 정복):
        ///   구간의 가운데 = 양 끝 평균 + 랜덤 값, 구간을 반으로 나눠 재귀 반복하며 랜덤 폭을 줄인다.
        /// 마지막으로 시작 자리를 평평하게 다듬는다.
        /// </summary>
        private static int[] GenerateHeights(int width, int seed, int[] spawnCols)
        {
            var rng = new System.Random(seed);
            int n = 1;
            while (n < width - 1) n <<= 1;              // 2의 거듭제곱 구간

            var noise = new float[n + 1];               // 양 끝 0에서 시작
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

            // 시작 자리 평지 (주변 높이의 평균으로)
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

        // 종 모양 언덕 (center에서 1, 멀어질수록 0)
        private static float Gauss(float t, float center, float width)
        {
            float d = (t - center) / width;
            return Mathf.Exp(-d * d);
        }

        // 도시 이름 → 항상 같은 시드 (string.GetHashCode는 실행마다 달라질 수 있어서 직접 계산)
        private static int StableSeed(string s)
        {
            int hash = 17;
            foreach (char ch in s) hash = hash * 31 + ch;
            return hash;
        }

        // ---------------------------------------------------------------- 씬 오브젝트

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T comp = go.GetComponent<T>();
            if (comp == null) comp = Undo.AddComponent<T>(go);
            return comp;
        }

        /// <summary>TerrainManager가 붙은 Tilemap을 찾고, 없으면 Grid/Terrain을 충돌 설정까지 만든다.</summary>
        private static Tilemap FindOrCreateTerrain()
        {
            var existing = Object.FindFirstObjectByType<TerrainManager>();
            if (existing != null) return existing.GetComponent<Tilemap>();

            GameObject terrainGo = GameObject.Find("Terrain");
            if (terrainGo == null || terrainGo.GetComponent<Tilemap>() == null)
            {
                var gridGo = new GameObject("Grid");
                Undo.RegisterCreatedObjectUndo(gridGo, "Stage");
                gridGo.AddComponent<Grid>().cellSize = new Vector3(1, 1, 0);

                terrainGo = new GameObject("Terrain");
                Undo.RegisterCreatedObjectUndo(terrainGo, "Stage");
                terrainGo.transform.SetParent(gridGo.transform, false);
                terrainGo.AddComponent<Tilemap>();
                terrainGo.AddComponent<TilemapRenderer>().sortingOrder = 0;
            }

            GetOrAdd<TilemapCollider2D>(terrainGo).compositeOperation = Collider2D.CompositeOperation.Merge;
            GetOrAdd<CompositeCollider2D>(terrainGo).geometryType = CompositeCollider2D.GeometryType.Polygons;
            terrainGo.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            GetOrAdd<TerrainManager>(terrainGo);
            GetOrAdd<DebugExplodeOnClick>(terrainGo);
            return terrainGo.GetComponent<Tilemap>();
        }

        private static Camera SetupCamera(float viewW, float viewH, Transform target)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                Debug.LogWarning("[StageBuilder] Main Camera가 없어 카메라 설정을 건너뜁니다.");
                return null;
            }

            Undo.RecordObject(cam.transform, "Stage");
            Undo.RecordObject(cam, "Stage");
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = UndergroundColor;
            float startX = target != null ? target.position.x : viewW / 2f;
            cam.transform.position = new Vector3(Mathf.Clamp(startX, viewW / 2f, MapWidth - viewW / 2f), viewH / 2f, -10f);

            var ppc = GetOrAdd<PixelPerfectCamera>(cam.gameObject);
            Undo.RecordObject(ppc, "Stage");
            ppc.assetsPPU = Ppu;
            ppc.refResolutionX = RefWidth;
            ppc.refResolutionY = RefHeight;
            ppc.gridSnapping = PixelPerfectCamera.GridSnapping.PixelSnapping;
            ppc.cropFrame = PixelPerfectCamera.CropFrame.None;

            // 가로로만 따라가기 (세로는 맵 높이 = 화면 높이라 고정)
            var follow = GetOrAdd<CameraFollow>(cam.gameObject);
            var so = new SerializedObject(follow);
            if (target != null) so.FindProperty("_target").objectReferenceValue = target;
            so.FindProperty("_offset").vector2Value = Vector2.zero;
            so.FindProperty("_clampToBounds").boolValue = true;
            so.FindProperty("_bounds").rectValue = new Rect(0, 0, MapWidth, viewH);
            so.ApplyModifiedProperties();
            return cam;
        }

        /// <summary>배경을 카메라 자식으로 붙여 화면에 고정. 배경 아래 끝(길바닥) = 골짜기 높이.</summary>
        private static void SetupBackground(Camera cam, Sprite far, float viewH)
        {
            GameObject bgGo = GameObject.Find("Background");
            if (bgGo == null)
            {
                bgGo = new GameObject("Background");
                Undo.RegisterCreatedObjectUndo(bgGo, "Stage");
            }
            Undo.SetTransformParent(bgGo.transform, cam.transform, "Stage");

            var sr = GetOrAdd<SpriteRenderer>(bgGo);
            Undo.RecordObject(sr, "Stage");
            Undo.RecordObject(bgGo.transform, "Stage");
            sr.sprite = far;
            sr.sortingOrder = -20;
            sr.drawMode = SpriteDrawMode.Simple;

            // 월드 기준: 배경 아래 끝이 y = MinGround 에 오도록. 카메라 y = viewH/2 고정.
            float camY = viewH / 2f;
            Bounds b = far.bounds; // 피벗 가운데 기준
            float worldCenterY = MinGround - b.min.y;
            bgGo.transform.localPosition = new Vector3(-b.center.x, worldCenterY - camY, 10f);
            bgGo.transform.localRotation = Quaternion.identity;
            bgGo.transform.localScale = Vector3.one;
        }

        private static Sprite LoadBackground(string path)
        {
            // 배경은 2배 크기(PPU 4)로 보이게 설정 보장
            if (AssetImporter.GetAtPath(path) is TextureImporter imp &&
                (imp.spritePixelsPerUnit != PixelArtImporter.BackgroundPixelsPerUnit || imp.filterMode != FilterMode.Point))
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spritePixelsPerUnit = PixelArtImporter.BackgroundPixelsPerUnit;
                imp.filterMode = FilterMode.Point;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Transform PlaceCharacters(int[] heights, int[] spawnCols)
        {
            CharacterMovement[] existing = Object.FindObjectsByType<CharacterMovement>(FindObjectsSortMode.None)
                .OrderBy(c => c.name).ToArray();
            if (existing.Length > 0)
            {
                // 이미 있으면 시작 자리로 옮기고, 첫 번째 캐릭터만 조작 가능하게 (카메라도 첫 번째를 따라감)
                for (int i = 0; i < existing.Length; i++)
                {
                    int col = spawnCols[Mathf.Min(i, spawnCols.Length - 1)];
                    Undo.RecordObject(existing[i].transform, "Stage");
                    existing[i].transform.position = new Vector3(col + 0.5f, heights[col] + 0.05f, 0f);
                    SetAcceptInput(existing[i], i == 0);
                }
                return existing[0].transform;
            }

            string[] names = { "Soldier", "Citizen" };
            Transform first = null;
            for (int i = 0; i < names.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{names[i]}.prefab");
                if (prefab == null)
                {
                    Debug.LogWarning($"[StageBuilder] {names[i]} 프리팹이 없습니다. 먼저 'Noryangjin > 캐릭터 시트 → 애니메이션 + 프리팹'을 실행하세요.");
                    continue;
                }

                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                Undo.RegisterCreatedObjectUndo(go, "Stage");
                int col = spawnCols[i];
                go.transform.position = new Vector3(col + 0.5f, heights[col] + 0.05f, 0f);
                go.name = $"Player{i + 1}_{names[i]}";
                if (first == null) first = go.transform;

                // 2번째 캐릭터는 턴 시스템 전까지 조작 끔
                SetAcceptInput(go.GetComponent<CharacterMovement>(), i == 0);
            }
            return first;
        }

        private static void SetAcceptInput(CharacterMovement movement, bool accept)
        {
            var so = new SerializedObject(movement);
            so.FindProperty("_acceptInput").boolValue = accept;
            so.ApplyModifiedProperties();
        }
    }
}
