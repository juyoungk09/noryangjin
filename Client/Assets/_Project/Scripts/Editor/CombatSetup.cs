using System;
using System.Collections.Generic;
using Noryangjin.Character;
using Noryangjin.Core;
using Noryangjin.UI;
using Noryangjin.Weapon;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Noryangjin.EditorTools
{
    public static class CombatSetup
    {
        private const string WeaponFolder = "Assets/_Project/ScriptableObjects/Weapons";
        private const string PrefabFolder = "Assets/_Project/Prefabs/Characters";
        private const string GrenadeSpritePath = "Assets/_Project/Art/Sprites/Weapons/grenade.png";
        private const string CrosshairPath = "Assets/_Project/Art/Sprites/Weapons/crosshair.png";

        [MenuItem("Noryangjin/전투 시스템 설치 (무기·체력·턴)", priority = 102)]
        public static void Run()
        {
            var log = new List<string>();
            ApplyToPrefabs(log);
            SetupScene(log);
            AssetDatabase.SaveAssets();

            string msg = string.Join("\n", log);
            Debug.Log("[CombatSetup]\n" + msg);
            EditorUtility.DisplayDialog("전투 시스템 설치", msg, "확인");
        }

        public static void ApplyToPrefabs(List<string> log = null)
        {
            CharacterSheetSetup.EnsureFolder(WeaponFolder);
            var grenadeSprite = AssetDatabase.LoadAssetAtPath<Sprite>(GrenadeSpritePath);
            var crosshair = AssetDatabase.LoadAssetAtPath<Sprite>(CrosshairPath);

            var grenade = GetOrCreate<GrenadeWeapon>("Grenade", w =>
            {
                w.DisplayName = "수류탄";
                w.UsesCharge = true;
            });
            if (grenade.ProjectileSprite == null) { grenade.ProjectileSprite = grenadeSprite; EditorUtility.SetDirty(grenade); }

            var gun = GetOrCreate<GunWeapon>("Gun", w =>
            {
                w.DisplayName = "총";
                w.UsesCharge = false;
            });

            var bat = GetOrCreate<MeleeWeapon>("Bat", w =>
            {
                w.DisplayName = "야구방망이";
                w.UsesCharge = false;
                w.Damage = 25;
                w.Knockback = 20f;
                w.UpwardBias = 0.8f;
                w.Reach = 1.4f;
                w.HitRadius = 1.2f;
                w.DigRadius = 0f;
                w.SwingColor = new Color(1f, 1f, 1f, 0.9f);
            });

            var shovel = GetOrCreate<MeleeWeapon>("Shovel", w =>
            {
                w.DisplayName = "야전삽";
                w.UsesCharge = false;
                w.Damage = 15;
                w.Knockback = 7f;
                w.UpwardBias = 0.4f;
                w.Reach = 1.6f;
                w.HitRadius = 1.1f;
                w.DigRadius = 1.8f;
                w.SwingColor = new Color(0.85f, 0.75f, 0.55f, 0.9f);
            });

            SetupPrefab("Soldier", new WeaponData[] { grenade, gun }, crosshair, log);
            SetupPrefab("Citizen", new WeaponData[] { bat, shovel }, crosshair, log);
            log?.Add($"무기 에셋: {WeaponFolder} (수류탄, 총, 야구방망이, 야전삽)");
        }

        private static T GetOrCreate<T>(string fileName, Action<T> init) where T : WeaponData
        {
            string path = $"{WeaponFolder}/{fileName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;

            asset = ScriptableObject.CreateInstance<T>();
            init(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void SetupPrefab(string name, WeaponData[] weapons, Sprite crosshair, List<string> log)
        {
            string path = $"{PrefabFolder}/{name}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                log?.Add($"⚠ {name} 프리팹이 없습니다 → 'Noryangjin > 캐릭터 시트 → 애니메이션 + 프리팹' 먼저 실행");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (root.GetComponent<CharacterHealth>() == null) root.AddComponent<CharacterHealth>();
                var user = root.GetComponent<WeaponUser>();
                if (user == null) user = root.AddComponent<WeaponUser>();
                user.SetWeapons(weapons, crosshair);
                NetworkSetup.AddNetworkComponents(root);

                var so = new SerializedObject(root.GetComponent<CharacterMovement>());
                SerializedProperty debug = so.FindProperty("_showDebug");
                if (debug != null) debug.boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, path);
                log?.Add($"{name}: 체력 + 무기 ({string.Join(", ", Array.ConvertAll(weapons, w => w.DisplayName))})");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void SetupScene(List<string> log)
        {
            var teams = UnityEngine.Object.FindFirstObjectByType<TeamManager>();
            if (teams == null)
            {
                log.Add("⚠ 씬에 Game(TeamManager) 오브젝트가 없습니다 → 'Noryangjin > 스테이지 만들기' 먼저 실행 후 다시 실행");
                return;
            }

            GameObject game = teams.gameObject;
            if (game.GetComponent<TurnManager>() == null) Undo.AddComponent<TurnManager>(game);
            if (game.GetComponent<GameHUD>() == null) Undo.AddComponent<GameHUD>(game);
            EditorSceneManager.MarkSceneDirty(game.scene);
            log.Add("씬: Game 오브젝트에 TurnManager(턴 15초) + GameHUD 추가 → Ctrl+S로 저장하세요");

            string scenePath = game.scene.path;
            if (!string.IsNullOrEmpty(scenePath))
            {
                var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
                if (!scenes.Exists(s => s.path == scenePath))
                {
                    scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
                    EditorBuildSettings.scenes = scenes.ToArray();
                    log.Add($"Build Profiles 씬 목록에 추가: {scenePath}");
                }
            }
        }
    }
}
