using System.Collections.Generic;
using System.IO;
using Noryangjin.Core;
using Noryangjin.Network;
using Noryangjin.Terrain;
using Noryangjin.UI;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Noryangjin.EditorTools
{
    public static class NetworkSetup
    {
        private const string MenuScenePath = "Assets/_Project/Scenes/Menu.unity";
        private const string LobbyScenePath = "Assets/_Project/Scenes/Lobby.unity";
        private const string GameScenePath = "Assets/_Project/Scenes/Game.unity";
        private const string PrefabFolder = "Assets/_Project/Prefabs/Characters";
        private const string BackgroundFolder = "Assets/_Project/Art/Sprites/Backgrounds";
        private const string MenuBackgroundPath = BackgroundFolder + "/noryangjin.png";
        private const string LobbyMapPath = BackgroundFolder + "/lobby.png";
        private const string StartBackgroundPath = BackgroundFolder + "/start.png";
        private const string SplashTitlePath = BackgroundFolder + "/노량진의 봄.png";
        private static readonly string[] CharacterPrefabs = { "Soldier", "Citizen" };

        [MenuItem("Noryangjin/LAN 멀티 + 로비 설치", priority = 103)]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var log = new List<string>();

            CombatSetup.ApplyToPrefabs(log);
            foreach (string name in CharacterPrefabs)
                AssetDatabase.ImportAsset($"{PrefabFolder}/{name}.prefab", ImportAssetOptions.ForceUpdate);

            SetupGameScene(log);
            SetupMenuScene(log);
            SetupLobbyScene(log);
            SetupBuildScenes(log);

            AssetDatabase.SaveAssets();
            string msg = string.Join("\n", log);
            Debug.Log("[NetworkSetup]\n" + msg);
            EditorUtility.DisplayDialog("LAN 멀티 + 로비 설치", msg, "확인");
        }

        public static void AddNetworkComponents(GameObject root)
        {
            if (root.GetComponent<NetworkObject>() == null) root.AddComponent<NetworkObject>();

            var nt = root.GetComponent<NetworkTransform>();
            if (nt == null) nt = root.AddComponent<NetworkTransform>();
            nt.SyncPositionX = true;
            nt.SyncPositionY = true;
            nt.SyncPositionZ = false;
            nt.SyncRotAngleX = false;
            nt.SyncRotAngleY = false;
            nt.SyncRotAngleZ = false;
            nt.SyncScaleX = false;
            nt.SyncScaleY = false;
            nt.SyncScaleZ = false;
            nt.Interpolate = true;

            if (root.GetComponent<NetCharacter>() == null) root.AddComponent<NetCharacter>();
        }

        private static void SetupGameScene(List<string> log)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != GameScenePath)
            {
                if (!File.Exists(GameScenePath))
                {
                    log.Add("⚠ Game 씬이 없음: " + GameScenePath);
                    return;
                }
                scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            }

            var teams = Object.FindFirstObjectByType<TeamManager>();
            if (teams == null)
            {
                log.Add("⚠ Game 씬에 TeamManager가 없음 → '스테이지 만들기' 먼저 실행");
                return;
            }

            GameObject game = teams.gameObject;
            if (game.GetComponent<NetworkObject>() == null) Undo.AddComponent<NetworkObject>(game);
            if (game.GetComponent<MatchNet>() == null) Undo.AddComponent<MatchNet>(game);
            SetupStageRuntime(log);
            SetupFieldItems(game, log);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.Add("Game 씬: NetworkObject + MatchNet 추가, 저장함");
        }

        private static void SetupFieldItems(GameObject game, List<string> log)
        {
            var items = game.GetComponent<Noryangjin.Weapon.FieldItems>();
            if (items == null) items = Undo.AddComponent<Noryangjin.Weapon.FieldItems>(game);
            var so = new SerializedObject(items);
            so.FindProperty("_mineSprite").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Sprites/Weapons/mine.png");
            so.FindProperty("_crateSprite").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Sprites/Weapons/crate.png");
            so.FindProperty("_parachuteSprite").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Sprites/Weapons/parachute.png");
            so.ApplyModifiedPropertiesWithoutUndo();
            log.Add("Game 씬: 지뢰·보급 상자 관리자(FieldItems) 추가");
        }

        private static void SetupStageRuntime(List<string> log)
        {
            var terrain = Object.FindFirstObjectByType<TerrainManager>();
            if (terrain == null)
            {
                log.Add("⚠ Game 씬에 TerrainManager가 없음");
                return;
            }

            var stage = terrain.GetComponent<StageRuntime>();
            if (stage == null) stage = Undo.AddComponent<StageRuntime>(terrain.gameObject);

            TileBase anchorTile = null;
            foreach (TileBase t in TerrainTileSetup.EnsureTiles())
                if (t != null && t.name == "ground_anchor") anchorTile = t;
            var terrainSo = new SerializedObject(terrain);
            SerializedProperty indestructible = terrainSo.FindProperty("_indestructibleTiles");
            indestructible.arraySize = anchorTile != null ? 1 : 0;
            if (anchorTile != null) indestructible.GetArrayElementAtIndex(0).objectReferenceValue = anchorTile;
            terrainSo.ApplyModifiedPropertiesWithoutUndo();
            if (anchorTile == null) log.Add("⚠ 철골 타일(ground_anchor) 못 찾음 → 공중 발판이 첫 폭발에 무너질 수 있음");

            SpriteRenderer background = null;
            if (Camera.main != null)
            {
                Transform bg = Camera.main.transform.Find("Background");
                if (bg != null) background = bg.GetComponent<SpriteRenderer>();
            }

            var sprites = new Sprite[Campaign.Regions.Length];
            var missing = new List<string>();
            Sprite fallback = null;
            for (int i = 0; i < sprites.Length; i++)
            {
                sprites[i] = LoadFarBackground(Campaign.Regions[i].Id);
                if (sprites[i] == null) missing.Add(Campaign.Regions[i].Name);
                else if (fallback == null) fallback = sprites[i];
            }
            for (int i = 0; i < sprites.Length; i++)
                if (sprites[i] == null) sprites[i] = fallback;

            var so = new SerializedObject(stage);
            so.FindProperty("_background").objectReferenceValue = background;
            SerializedProperty arr = so.FindProperty("_regionBackgrounds");
            arr.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            log.Add("Game 씬: 지역별 지형·배경 자동 생성(StageRuntime) 연결" +
                    (background == null ? " ⚠ 카메라 아래 Background를 못 찾음" : ""));
            if (missing.Count > 0)
                log.Add($"⚠ 배경 그림 없음: {string.Join(", ", missing)} → 임시로 다른 배경 사용\n   (Backgrounds/<id>.png 240×135 넣고 이 메뉴 다시 실행, 광주 = gwangju.png)");
        }

        private static Sprite LoadFarBackground(string id)
        {
            string farPath = $"{BackgroundFolder}/Far/{id}_far.png";
            string fullPath = $"{BackgroundFolder}/{id}.png";
            if (!File.Exists(farPath) && File.Exists(fullPath)) CreateFarBackground(fullPath, farPath);
            if (!File.Exists(farPath)) return null;

            if (AssetImporter.GetAtPath(farPath) is TextureImporter imp &&
                (imp.spritePixelsPerUnit != PixelArtImporter.BackgroundPixelsPerUnit || imp.filterMode != FilterMode.Point))
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spritePixelsPerUnit = PixelArtImporter.BackgroundPixelsPerUnit;
                imp.filterMode = FilterMode.Point;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(farPath);
        }

        private static void CreateFarBackground(string fullPath, string farPath)
        {
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            src.LoadImage(File.ReadAllBytes(fullPath));
            Color32[] px = src.GetPixels32();
            int w = src.width, h = src.height;

            int groundRows = 0;
            for (int y = 0; y < h; y++)
            {
                Color32 c = px[y * w];
                bool ground = (c.r == 65 && c.g == 65 && c.b == 65) || (c.r == 111 && c.g == 99 && c.b == 70);
                if (!ground) break;
                groundRows = y + 1;
            }

            int farH = h - groundRows;
            var rows = new Color32[w * farH];
            System.Array.Copy(px, groundRows * w, rows, 0, w * farH);

            var far = new Texture2D(w, farH, TextureFormat.RGBA32, false);
            far.SetPixels32(rows);
            far.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(farPath));
            File.WriteAllBytes(farPath, far.EncodeToPNG());
            Object.DestroyImmediate(src);
            Object.DestroyImmediate(far);
            AssetDatabase.ImportAsset(farPath, ImportAssetOptions.ForceUpdate);
        }

        private static void SetupMenuScene(List<string> log)
        {
            Scene active = SceneManager.GetActiveScene();
            bool exists = File.Exists(MenuScenePath);
            Scene menu = exists
                ? EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Additive)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(menu);

            Camera cam = null;
            MainMenu mainMenu = null;
            foreach (GameObject root in menu.GetRootGameObjects())
            {
                if (cam == null) cam = root.GetComponentInChildren<Camera>();
                if (mainMenu == null) mainMenu = root.GetComponentInChildren<MainMenu>();
            }

            if (cam == null) CreateCamera(new Color32(30, 26, 60, 255));
            if (mainMenu == null) mainMenu = new GameObject("MainMenu").AddComponent<MainMenu>();

            var so = new SerializedObject(mainMenu);
            ApplyStartImages(so);
            SerializedProperty prefabs = so.FindProperty("_networkPrefabs");
            prefabs.arraySize = CharacterPrefabs.Length;
            for (int i = 0; i < CharacterPrefabs.Length; i++)
                prefabs.GetArrayElementAtIndex(i).objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{CharacterPrefabs[i]}.prefab");
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(menu, MenuScenePath);
            if (active.IsValid()) SceneManager.SetActiveScene(active);
            EditorSceneManager.CloseScene(menu, true);
            log.Add((exists ? "Menu 씬 갱신: " : "Menu 씬 만듦: ") + MenuScenePath);
        }

        private static void SetupLobbyScene(List<string> log)
        {
            Scene active = SceneManager.GetActiveScene();
            bool exists = File.Exists(LobbyScenePath);
            Scene lobby = exists
                ? EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Additive)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(lobby);

            Camera cam = null;
            LobbyMap map = null;
            foreach (GameObject root in lobby.GetRootGameObjects())
            {
                if (cam == null) cam = root.GetComponentInChildren<Camera>();
                if (map == null) map = root.GetComponentInChildren<LobbyMap>();
            }

            if (cam == null) CreateCamera(new Color32(203, 219, 252, 255));
            if (map == null)
            {
                var go = new GameObject("Lobby");
                go.AddComponent<NetworkObject>();
                map = go.AddComponent<LobbyMap>();
            }

            var mapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(LobbyMapPath);
            var so = new SerializedObject(map);
            so.FindProperty("_map").objectReferenceValue = mapTexture;
            so.ApplyModifiedPropertiesWithoutUndo();

            SetupStoryPlayer(map.gameObject, log);

            EditorSceneManager.SaveScene(lobby, LobbyScenePath);
            if (active.IsValid()) SceneManager.SetActiveScene(active);
            EditorSceneManager.CloseScene(lobby, true);
            log.Add((exists ? "Lobby 씬 갱신: " : "Lobby 씬 만듦: ") + LobbyScenePath +
                    (mapTexture == null ? " ⚠ lobby.png를 못 찾음" : ""));
        }

        private const string StoryJsonPath = "Assets/_Project/Data/Story/story.json";
        private const string PortraitFolder = "Assets/_Project/Art/Sprites/Portraits";

        [MenuItem("Noryangjin/스토리 그림 다시 연결 (Lobby 씬)", priority = 107)]
        public static void RelinkPortraits()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(LobbyScenePath);
            var story = Object.FindFirstObjectByType<StoryPlayer>();
            if (story == null)
            {
                EditorUtility.DisplayDialog("스토리 그림", "Lobby 씬에 StoryPlayer가 없음 → 'LAN 멀티 + 로비 설치' 먼저 실행", "확인");
                return;
            }
            var log = new List<string>();
            SetupStoryPlayer(story.gameObject, log);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EditorUtility.DisplayDialog("스토리 그림", string.Join("\n", log), "확인");
        }

        private static void ApplyStartImages(SerializedObject menu)
        {
            foreach (string path in PixelArtImporter.HiResImages)
            {
                if (AssetImporter.GetAtPath(path) is not TextureImporter importer) continue;
                PixelArtImporter.ApplyHiResSettings(importer);
                importer.SaveAndReimport();
            }
            var start = AssetDatabase.LoadAssetAtPath<Texture2D>(StartBackgroundPath);
            menu.FindProperty("_background").objectReferenceValue = start != null ? start : AssetDatabase.LoadAssetAtPath<Texture2D>(MenuBackgroundPath);
            menu.FindProperty("_splashTitle").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(SplashTitlePath);
        }

        [MenuItem("Noryangjin/시작 화면 적용 (Menu 씬)", priority = 108)]
        public static void ApplyStartScreen()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(MenuScenePath);
            var menu = Object.FindFirstObjectByType<MainMenu>();
            if (menu == null)
            {
                EditorUtility.DisplayDialog("시작 화면", "Menu 씬에 MainMenu가 없음 → 'LAN 멀티 + 로비 설치' 먼저 실행", "확인");
                return;
            }
            var so = new SerializedObject(menu);
            ApplyStartImages(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            bool ok = so.FindProperty("_background").objectReferenceValue != null && so.FindProperty("_splashTitle").objectReferenceValue != null;
            EditorUtility.DisplayDialog("시작 화면", ok ? "start.png 배경 + 노량진의 봄 인트로 적용하고 Menu 씬 저장함" : "⚠ 그림을 못 찾음 (Backgrounds 폴더 확인)", "확인");
        }

                private static void SetupStoryPlayer(GameObject lobbyGo, List<string> log)
        {
            var story = lobbyGo.GetComponent<StoryPlayer>();
            if (story == null) story = lobbyGo.AddComponent<StoryPlayer>();

            var portraits = new List<(string id, Sprite sprite)>();
            foreach (string id in Campaign.TeamIds)
            {
                Sprite first = null;
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath($"Assets/_Project/Art/Sprites/Characters/{id}.png"))
                    if (o is Sprite s && s.name == $"{id}_0") first = s;
                if (first != null) portraits.Add((id, first));
            }

            if (AssetDatabase.IsValidFolder(PortraitFolder))
            {
                foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { PortraitFolder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    if (sprite == null) continue;
                    string id = Path.GetFileNameWithoutExtension(path);
                    portraits.RemoveAll(p => p.id == id);
                    portraits.Add((id, sprite));
                }
            }

            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(StoryJsonPath);
            var so = new SerializedObject(story);
            so.FindProperty("_json").objectReferenceValue = json;
            SerializedProperty list = so.FindProperty("_portraits");
            list.arraySize = portraits.Count;
            for (int i = 0; i < portraits.Count; i++)
            {
                SerializedProperty e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("id").stringValue = portraits[i].id;
                e.FindPropertyRelative("sprite").objectReferenceValue = portraits[i].sprite;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            log.Add($"스토리: {StoryJsonPath}" + (json == null ? " ⚠ 파일 없음" : "") +
                    $", 캐릭터 그림 {portraits.Count}개 ({string.Join(", ", portraits.ConvertAll(p => p.id))})");
        }

        private static Camera CreateCamera(Color background)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
            return cam;
        }

        private static void SetupBuildScenes(List<string> log)
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MenuScenePath, true),
                new EditorBuildSettingsScene(LobbyScenePath, true),
                new EditorBuildSettingsScene(GameScenePath, true),
            };
            log.Add("Build Profiles 씬 목록: Menu(0), Lobby(1), Game(2)");
        }
    }
}
