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
        private const string BrickSpritePath = "Assets/_Project/Art/Sprites/Weapons/brick.png";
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

            var grenade = GetOrCreate<GrenadeWeapon>("Grenade", ApplyGrenadeBalance);
            if (grenade.ProjectileSprite == null) { grenade.ProjectileSprite = grenadeSprite; EditorUtility.SetDirty(grenade); }

            var gun = GetOrCreate<GunWeapon>("Gun", w =>
            {
                w.DisplayName = "총";
                w.UsesCharge = false;
            });

            var bat = GetOrCreate<MeleeWeapon>("Bat", ApplyBatBalance);

            var shovel = GetOrCreate<MeleeWeapon>("Shovel", ApplyShovelBalance);

            var mine = GetOrCreate<MineWeapon>("Mine", w =>
            {
                w.DisplayName = "지뢰";
                w.UsesCharge = false;
            });

            var rope = GetOrCreate<RopeWeapon>("Rope", w =>
            {
                w.DisplayName = "갈고리 로프";
                w.UsesCharge = false;
                w.MaxUses = 3;
            });
            var pogo = GetOrCreate<PogoWeapon>("Pogo", w =>
            {
                w.DisplayName = "콩콩이";
                w.UsesCharge = false;
                w.MaxUses = 3;
            });

            SetupPrefab("Soldier", new WeaponData[] { grenade, gun, mine, rope }, crosshair, log);
            var brick = GetOrCreate<BrickWeapon>("Brick", ApplyBrickBalance);
            if (brick.ProjectileSprite == null)
            {
                brick.ProjectileSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BrickSpritePath);
                EditorUtility.SetDirty(brick);
            }

            ApplyIcons();
            SetupPrefab("Citizen", new WeaponData[] { bat, shovel, brick, pogo }, crosshair, log);
            log?.Add($"무기 에셋: {WeaponFolder} (수류탄, 총, 지뢰, 갈고리 로프, 야구방망이, 야전삽, 벽돌, 콩콩이)");
        }

        [MenuItem("Noryangjin/무기 밸런스 적용", priority = 104)]
        public static void ApplyMeleeBalance()
        {
            var bat = AssetDatabase.LoadAssetAtPath<MeleeWeapon>($"{WeaponFolder}/Bat.asset");
            var shovel = AssetDatabase.LoadAssetAtPath<MeleeWeapon>($"{WeaponFolder}/Shovel.asset");
            var grenade = AssetDatabase.LoadAssetAtPath<GrenadeWeapon>($"{WeaponFolder}/Grenade.asset");
            if (grenade != null)
            {
                ApplyGrenadeBalance(grenade);
                EditorUtility.SetDirty(grenade);
            }
            if (bat == null || shovel == null)
            {
                EditorUtility.DisplayDialog("무기 밸런스", "무기 에셋이 없음 → '전투 시스템 설치' 먼저 실행", "확인");
                return;
            }
            ApplyBatBalance(bat);
            ApplyShovelBalance(shovel);
            EditorUtility.SetDirty(bat);
            EditorUtility.SetDirty(shovel);
            ApplyIcons();
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("무기 밸런스",
                "야구방망이: 꾹 눌러 풀스윙, 데미지 20~40, 넉백 10~24, 땅 못 팜\n" +
                "야전삽: 데미지 5, 조준 방향으로 6칸 굴 파기\n" +
                "수류탄: 데미지 범위 5.5칸, 땅 파괴 3.2칸, 최대 데미지 45", "확인");
        }

        private static readonly (string asset, string icon)[] Icons =
        {
            ("Grenade", "grenade"), ("Gun", "icon_gun"), ("Mine", "mine"),
            ("Bat", "icon_bat"), ("Shovel", "icon_shovel"), ("Brick", "brick"),
            ("Rope", "icon_rope"), ("Pogo", "icon_pogo"),
        };

        [MenuItem("Noryangjin/무기 아이콘 적용", priority = 106)]
        public static void ApplyIcons()
        {
            foreach (var (asset, icon) in Icons)
            {
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>($"{WeaponFolder}/{asset}.asset");
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/_Project/Art/Sprites/Weapons/{icon}.png");
                if (weapon == null || sprite == null || weapon.Icon == sprite) continue;
                weapon.Icon = sprite;
                EditorUtility.SetDirty(weapon);
            }
            AssetDatabase.SaveAssets();
        }

        private static void ApplyGrenadeBalance(GrenadeWeapon w)
        {
            w.DisplayName = "수류탄";
            w.UsesCharge = true;
            w.TerrainRadius = 3.2f;
            w.DamageRadius = 5.5f;
            w.MaxDamage = 45;
            w.Knockback = 14f;
        }

        private static void ApplyBatBalance(MeleeWeapon w)
        {
            w.DisplayName = "야구방망이";
            w.UsesCharge = true;
            w.ChargeTime = 0.9f;
            w.MinDamage = 16;
            w.Damage = 34;
            w.MinKnockback = 10f;
            w.Knockback = 24f;
            w.UpwardBias = 0.8f;
            w.Reach = 1.4f;
            w.HitRadius = 1.2f;
            w.DigRadius = 0f;
            w.DigLength = 0f;
            w.SwingColor = new Color(1f, 1f, 1f, 0.9f);
        }

        private static void ApplyBrickBalance(BrickWeapon w)
        {
            w.DisplayName = "벽돌";
            w.UsesCharge = true;
            w.ChargeTime = 1.1f;
            w.MinSpeed = 6f;
            w.MaxSpeed = 24f;
            w.GravityScale = 2f;
            w.WindFactor = 0.5f;
            w.Radius = 0.25f;
            w.Damage = 20;
            w.Knockback = 6f;
            w.TerrainRadius = 0.8f;
        }

        [MenuItem("Noryangjin/팀 인원 4 대 4로 (Game 씬)", priority = 105)]
        public static void SetCitizenCount()
        {
            SetTeamCount(0, 4);
            SetTeamCount(1, 4);
        }

        private static void SetTeamCount(int team, int count)
        {
            const string gameScene = "Assets/_Project/Scenes/Game.unity";
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != gameScene) scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(gameScene);

            var teams = UnityEngine.Object.FindFirstObjectByType<TeamManager>();
            if (teams == null)
            {
                EditorUtility.DisplayDialog("팀 인원", "Game 씬에 TeamManager가 없음", "확인");
                return;
            }
            var so = new SerializedObject(teams);
            SerializedProperty list = so.FindProperty("_teams");
            if (team >= list.arraySize) return;
            list.GetArrayElementAtIndex(team).FindPropertyRelative("Count").intValue = count;
            so.ApplyModifiedProperties();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            EditorUtility.DisplayDialog("팀 인원", $"{list.GetArrayElementAtIndex(team).FindPropertyRelative("Name").stringValue} 팀 {count}명으로 바꾸고 저장함", "확인");
        }

        private static void ApplyShovelBalance(MeleeWeapon w)
        {
            w.DisplayName = "야전삽";
            w.UsesCharge = false;
            w.MinDamage = 5;
            w.Damage = 5;
            w.MinKnockback = 3f;
            w.Knockback = 3f;
            w.UpwardBias = 0.3f;
            w.Reach = 1.4f;
            w.HitRadius = 1.0f;
            w.DigRadius = 1.5f;
            w.DigLength = 6f;
            w.SwingColor = new Color(0.85f, 0.75f, 0.55f, 0.9f);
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
            log.Add("씬: Game 오브젝트에 TurnManager(턴 10초) + GameHUD 추가 → Ctrl+S로 저장하세요");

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
