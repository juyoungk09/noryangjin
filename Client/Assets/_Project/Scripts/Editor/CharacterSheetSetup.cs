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
    /// <summary>
    /// 메뉴: Noryangjin > 캐릭터 시트 → 애니메이션 + 프리팹
    /// Art/Sprites/Characters 의 가로로 이어붙인 시트(높이 24px, 프레임 24×24)를
    /// 1) 프레임별 스프라이트로 자르고 (기준점: 발밑)
    /// 2) Idle / Walk / Hurt / Dead 애니메이션 클립과 Animator Controller를 만들고
    /// 3) 바로 쓸 수 있는 캐릭터 프리팹을 만든다.
    /// 다시 실행하면 클립과 프리팹을 갱신한다 (스프라이트 참조는 유지).
    /// </summary>
    public static class CharacterSheetSetup
    {
        private const string SheetFolder = "Assets/_Project/Art/Sprites/Characters";
        private const string AnimFolder = "Assets/_Project/Art/Animations";
        private const string PrefabFolder = "Assets/_Project/Prefabs/Characters";
        private const int FrameSize = 24;

        // 프레임 배치 (시트 순서): 0~1 Idle, 2~5 Walk, 6 Hurt, 7 Dead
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

                string id = Path.GetFileNameWithoutExtension(path);   // soldier
                string title = char.ToUpper(id[0]) + id.Substring(1); // Soldier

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

            AssetDatabase.SaveAssets();
            string msg = done.Count > 0
                ? $"완료: {string.Join(", ", done)}\n\nPrefabs/Characters 의 프리팹을 씬에 끌어다 놓으면 됩니다."
                : $"{SheetFolder} 에 192×24 크기의 시트가 없습니다.";
            Debug.Log("[CharacterSheetSetup] " + msg);
            EditorUtility.DisplayDialog("캐릭터 시트", msg, "확인");
        }

        // ---------------------------------------------------------------- 자르기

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

            // 다시 실행해도 같은 ID를 쓰도록 (애니메이션 참조가 끊어지지 않게)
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

        // ---------------------------------------------------------------- 애니메이션

        private static AnimatorController BuildAnimations(string title, Sprite[] f)
        {
            string folder = $"{AnimFolder}/{title}";
            EnsureFolder(folder);

            AnimationClip idle = MakeClip($"{folder}/{title}_Idle.anim", IdleFrames.Select(i => f[i]).ToArray(), 2f, true);
            AnimationClip walk = MakeClip($"{folder}/{title}_Walk.anim", WalkFrames.Select(i => f[i]).ToArray(), 8f, true);
            AnimationClip hurt = MakeClip($"{folder}/{title}_Hurt.anim", new[] { f[HurtFrame] }, 2.5f, false); // 0.4초
            AnimationClip dead = MakeClip($"{folder}/{title}_Dead.anim", new[] { f[DeadFrame] }, 1f, false);

            string ctrlPath = $"{folder}/{title}.controller";
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
            if (ctrl != null)
            {
                // 이미 있으면 상태의 클립만 갱신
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

            t = sHurt.AddTransition(sIdle);           // 피격 모션이 끝나면 Idle로
            t.hasExitTime = true; t.exitTime = 1f; t.duration = 0f; t.hasFixedDuration = true;

            t = Instant(sm.AddAnyStateTransition(sDead));
            t.AddCondition(AnimatorConditionMode.If, 0, "Dead");
            t = Instant(sDead.AddTransition(sIdle));    // 되살리기 (테스트용)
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

            // 마지막 프레임도 1/fps 동안 보이도록 끝에 같은 그림을 한 번 더 둔다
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

        // ---------------------------------------------------------------- 프리팹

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

                // 24×24 프레임 중 몸통 부분만 (가로 12px, 세로 22px), 발밑 기준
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
