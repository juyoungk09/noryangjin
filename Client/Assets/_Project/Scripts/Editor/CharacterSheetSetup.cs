using System.Collections.Generic;
using System.IO;
using System.Linq;
using Noryangjin.Character;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace Noryangjin.EditorTools
{
    public static class CharacterSheetSetup
    {
        private const string SheetFolder = "Assets/_Project/Art/Sprites/Characters";
        private const string AnimFolder = "Assets/_Project/Art/Animations";
        private const string PrefabFolder = "Assets/_Project/Prefabs/Characters";
        private const int FrameSize = 24;

        private static readonly int[] IdleFrames = { 0, 1 };
        private static readonly int[] WalkFrames = { 2, 3, 4, 5 };
        private const int HurtFrame = 6;
        private const int DeadFrame = 7;
        private const int FrameCount = 8;

        [MenuItem("Noryangjin/캐릭터 시트 → 애니메이션 + 프리팹", priority = 101)]
        public static void Run()
        {
            var done = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SheetFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex == null || tex.height != FrameSize || tex.width != FrameSize * FrameCount) continue;

                string id = Path.GetFileNameWithoutExtension(path);
                string title = char.ToUpper(id[0]) + id.Substring(1);

                Sprite[] frames = Slice(path, id);
                if (frames.Length < FrameCount)
                {
                    Debug.LogError($"[CharacterSheetSetup] {path}: 프레임 {frames.Length}개 (8개 필요)");
                    continue;
                }

                AnimatorController controller = BuildAnimations(title, frames);
                BuildPrefab(title, frames[0], controller);
                done.Add(title);
            }

            if (done.Count > 0) CombatSetup.ApplyToPrefabs();

            AssetDatabase.SaveAssets();
            string msg = done.Count > 0
                ? $"완료: {string.Join(", ", done)}\n\nPrefabs/Characters 의 프리팹을 씬에 끌어다 놓으면 됩니다."
                : $"{SheetFolder} 에 192×24 크기의 시트가 없습니다.";
            Debug.Log("[CharacterSheetSetup] " + msg);
            EditorUtility.DisplayDialog("캐릭터 시트", msg, "확인");
        }

        private static Sprite[] Slice(string path, string id)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = PixelArtImporter.PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider dp = factory.GetSpriteEditorDataProviderFromObject(importer);
            dp.InitSpriteEditorDataProvider();

            Dictionary<string, GUID> oldIds = dp.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);

            var rects = new List<SpriteRect>();
            for (int i = 0; i < FrameCount; i++)
            {
                string name = $"{id}_{i}";
                rects.Add(new SpriteRect
                {
                    name = name,
                    rect = new Rect(i * FrameSize, 0, FrameSize, FrameSize),
                    alignment = SpriteAlignment.BottomCenter,
                    pivot = new Vector2(0.5f, 0f),
                    spriteID = oldIds.TryGetValue(name, out GUID g) ? g : GUID.Generate(),
                });
            }
            dp.SetSpriteRects(rects.ToArray());

            var nameIds = dp.GetDataProvider<ISpriteNameFileIdDataProvider>();
            nameIds?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));

            dp.Apply();
            importer.SaveAndReimport();

            return AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1)))
                .ToArray();
        }

        private static AnimatorController BuildAnimations(string title, Sprite[] f)
        {
            string folder = $"{AnimFolder}/{title}";
            EnsureFolder(folder);

            AnimationClip idle = MakeClip($"{folder}/{title}_Idle.anim", IdleFrames.Select(i => f[i]).ToArray(), 2f, true);
            AnimationClip walk = MakeClip($"{folder}/{title}_Walk.anim", WalkFrames.Select(i => f[i]).ToArray(), 8f, true);
            AnimationClip hurt = MakeClip($"{folder}/{title}_Hurt.anim", new[] { f[HurtFrame] }, 2.5f, false);
            AnimationClip dead = MakeClip($"{folder}/{title}_Dead.anim", new[] { f[DeadFrame] }, 1f, false);

            string ctrlPath = $"{folder}/{title}.controller";
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
            if (ctrl != null)
            {
                foreach (ChildAnimatorState s in ctrl.layers[0].stateMachine.states)
                {
                    if (s.state.name == "Idle") s.state.motion = idle;
                    else if (s.state.name == "Walk") s.state.motion = walk;
                    else if (s.state.name == "Hurt") s.state.motion = hurt;
                    else if (s.state.name == "Dead") s.state.motion = dead;
                }
                EditorUtility.SetDirty(ctrl);
                return ctrl;
            }

            ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState sIdle = sm.AddState("Idle", new Vector3(300, 0));
            AnimatorState sWalk = sm.AddState("Walk", new Vector3(300, 100));
            AnimatorState sHurt = sm.AddState("Hurt", new Vector3(550, 0));
            AnimatorState sDead = sm.AddState("Dead", new Vector3(550, 100));
            sIdle.motion = idle; sWalk.motion = walk; sHurt.motion = hurt; sDead.motion = dead;
            sm.defaultState = sIdle;

            AnimatorStateTransition t;
            t = Instant(sIdle.AddTransition(sWalk)); t.AddCondition(AnimatorConditionMode.If, 0, "IsMoving");
            t = Instant(sWalk.AddTransition(sIdle)); t.AddCondition(AnimatorConditionMode.IfNot, 0, "IsMoving");

            t = Instant(sm.AddAnyStateTransition(sHurt));
            t.AddCondition(AnimatorConditionMode.If, 0, "Hurt");
            t.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");

            t = sHurt.AddTransition(sIdle);
            t.hasExitTime = true; t.exitTime = 1f; t.duration = 0f; t.hasFixedDuration = true;

            t = Instant(sm.AddAnyStateTransition(sDead));
            t.AddCondition(AnimatorConditionMode.If, 0, "Dead");
            t = Instant(sDead.AddTransition(sIdle));
            t.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static AnimatorStateTransition Instant(AnimatorStateTransition t)
        {
            t.hasExitTime = false;
            t.duration = 0f;
            t.hasFixedDuration = true;
            t.canTransitionToSelf = false;
            return t;
        }

        private static AnimationClip MakeClip(string path, Sprite[] sprites, float fps, bool loop)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool isNew = clip == null;
            if (isNew) clip = new AnimationClip();
            clip.frameRate = fps;

            var keys = new ObjectReferenceKeyframe[sprites.Length + 1];
            for (int i = 0; i < sprites.Length; i++)
                keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = sprites[i] };
            keys[sprites.Length] = new ObjectReferenceKeyframe { time = sprites.Length / fps, value = sprites[^1] };

            var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            if (isNew) AssetDatabase.CreateAsset(clip, path);
            else EditorUtility.SetDirty(clip);
            return clip;
        }

        private static void BuildPrefab(string title, Sprite firstFrame, RuntimeAnimatorController controller)
        {
            EnsureFolder(PrefabFolder);
            var go = new GameObject(title);
            try
            {
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = firstFrame;
                sr.sortingOrder = 10;

                go.AddComponent<Animator>().runtimeAnimatorController = controller;

                var rb = go.AddComponent<Rigidbody2D>();
                rb.gravityScale = 3f;
                rb.freezeRotation = true;
                rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

                var col = go.AddComponent<CapsuleCollider2D>();
                go.AddComponent<CharacterMovement>();
                go.AddComponent<CharacterAnimator>();

                col.direction = CapsuleDirection2D.Vertical;
                col.size = new Vector2(1.5f, 2.75f);
                col.offset = new Vector2(0f, 1.375f);

                PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabFolder}/{title}.prefab");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
