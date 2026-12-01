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
    public static class StageBuilder
    {
        public const int MapWidth = StageGenerator.MapWidth;
        public const int RefWidth = 480;
        public const int RefHeight = 270;
        private const int MinGround = StageGenerator.MinGround;

        private const string FarFolder = "Assets/_Project/Art/Sprites/Backgrounds/Far";
        private const string PrefabFolder = "Assets/_Project/Prefabs/Characters";
        private const string TopTileName = "ground_top";
        private const string FillTileName = "ground";
        private const string AnchorTileName = "ground_anchor";
        private const int Ppu = PixelArtImporter.PixelsPerUnit;

        private static readonly Color UndergroundColor = new Color32(38, 38, 42, 255);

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

            float viewW = RefWidth / (float)Ppu;
            float viewH = RefHeight / (float)Ppu;
            StageGenerator.Layout layout = StageGenerator.Generate(city);
            TileBase anchor = tiles.FirstOrDefault(t => t.name == AnchorTileName);

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();

            Tilemap tilemap = FindOrCreateTerrain();
            Undo.RegisterCompleteObjectUndo(tilemap, "Stage");
            StageGenerator.Paint(tilemap, layout, top, fill, anchor);

            var tmSo = new SerializedObject(tilemap.GetComponent<TerrainManager>());
            tmSo.FindProperty("_topTile").objectReferenceValue = top;
            tmSo.FindProperty("_fillTile").objectReferenceValue = fill;
            SerializedProperty indestructible = tmSo.FindProperty("_indestructibleTiles");
            indestructible.arraySize = anchor != null ? 1 : 0;
            if (anchor != null) indestructible.GetArrayElementAtIndex(0).objectReferenceValue = anchor;
            tmSo.ApplyModifiedProperties();

            RemoveSceneCharacters();

            Camera cam = SetupCamera(viewW, viewH, null);
            if (cam != null)
            {
                SetupBackground(cam, farSprite, viewH);
                SetupGameSystems(cam, tilemap.gameObject);
            }

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(tilemap.gameObject.scene);
            Debug.Log($"[StageBuilder] '{city}' 스테이지: {layout.Width}×{layout.Height}칸");
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T comp = go.GetComponent<T>();
            if (comp == null) comp = Undo.AddComponent<T>(go);
            return comp;
        }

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

            var follow = GetOrAdd<CameraFollow>(cam.gameObject);
            var so = new SerializedObject(follow);
            if (target != null) so.FindProperty("_target").objectReferenceValue = target;
            so.FindProperty("_offset").vector2Value = Vector2.zero;
            so.FindProperty("_clampToBounds").boolValue = true;
            so.FindProperty("_bounds").rectValue = new Rect(0, 0, MapWidth, viewH);
            so.ApplyModifiedProperties();
            return cam;
        }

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

            float camY = viewH / 2f;
            Bounds b = far.bounds;
            float worldCenterY = MinGround - b.min.y;
            bgGo.transform.localPosition = new Vector3(-b.center.x, worldCenterY - camY, 10f);
            bgGo.transform.localRotation = Quaternion.identity;
            bgGo.transform.localScale = Vector3.one;

            var fitter = GetOrAdd<BackgroundFitter>(bgGo);
            var so = new SerializedObject(fitter);
            so.FindProperty("_groundY").floatValue = MinGround;
            so.ApplyModifiedProperties();
        }

        private static Sprite LoadBackground(string path)
        {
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

        private const string MarkerPath = "Assets/_Project/Art/Sprites/UI/active_marker.png";

        private static void RemoveSceneCharacters()
        {
            foreach (CharacterMovement m in Object.FindObjectsByType<CharacterMovement>(FindObjectsSortMode.None))
                Undo.DestroyObjectImmediate(m.gameObject);
        }

        private static void SetupGameSystems(Camera cam, GameObject terrainGo)
        {
            var oldSpawn = terrainGo.GetComponent<SpawnManager>();
            if (oldSpawn != null) Undo.DestroyObjectImmediate(oldSpawn);

            GameObject game = GameObject.Find("Game");
            if (game == null)
            {
                game = new GameObject("Game");
                Undo.RegisterCreatedObjectUndo(game, "Stage");
            }
            SpawnManager spawn = GetOrAdd<SpawnManager>(game);
            TeamManager team = GetOrAdd<TeamManager>(game);

            var so = new SerializedObject(team);
            so.FindProperty("_spawn").objectReferenceValue = spawn;
            so.FindProperty("_cameraFollow").objectReferenceValue = cam.GetComponent<CameraFollow>();
            so.FindProperty("_markerSprite").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(MarkerPath);

            SerializedProperty teams = so.FindProperty("_teams");
            if (teams.arraySize == 0)
            {
                (string name, string prefab)[] defaults = { ("군인", "Soldier"), ("시민", "Citizen") };
                teams.arraySize = defaults.Length;
                for (int i = 0; i < defaults.Length; i++)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{defaults[i].prefab}.prefab");
                    if (prefab == null)
                        Debug.LogWarning($"[StageBuilder] {defaults[i].prefab} 프리팹이 없습니다. 먼저 'Noryangjin > 캐릭터 시트 → 애니메이션 + 프리팹'을 실행하세요.");
                    SerializedProperty e = teams.GetArrayElementAtIndex(i);
                    e.FindPropertyRelative("Name").stringValue = defaults[i].name;
                    e.FindPropertyRelative("Prefab").objectReferenceValue = prefab;
                    e.FindPropertyRelative("Count").intValue = 4;
                }
            }
            so.ApplyModifiedProperties();
        }
    }
}
