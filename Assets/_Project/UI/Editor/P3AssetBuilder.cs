using System;
using System.Collections.Generic;
using System.Linq;
using KnownIssues.Core;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace KnownIssues.UI.EditorTools
{
    /// <summary>
    /// Builds every P3 asset: Animator controllers and clips for the UI panels, Resources/GameUI.prefab,
    /// the MainMenu scene, and the Room 4 (v1.3) prefab. Safe to run again: animations are only created
    /// when missing, and the prefab, room and scene are rebuilt from code.
    /// Menu: Working as Intended > P3 > Build All P3 Assets.
    /// </summary>
    public static class P3AssetBuilder
    {
        const string UIRoot = "Assets/_Project/UI";
        const string AnimFolder = UIRoot + "/Animations";
        const string ResourcesFolder = UIRoot + "/Resources";
        const string ScenesFolder = UIRoot + "/Scenes";
        const string GameUIPrefabPath = ResourcesFolder + "/GameUI.prefab";
        public const string MainMenuScenePath = ScenesFolder + "/MainMenu.unity";
        const string MainScenePath = "Assets/_Project/Scenes/Main.unity";

        [MenuItem("Working as Intended/P3/Build All P3 Assets")]
        public static void BuildAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            BuildAllNoPrompt();
        }

        /// <summary>Entry point for batch mode: -executeMethod KnownIssues.UI.EditorTools.P3AssetBuilder.BuildAllBatch</summary>
        public static void BuildAllBatch() => BuildAllNoPrompt();

        static void BuildAllNoPrompt()
        {
            EnsureFolder(AnimFolder);
            EnsureFolder(ResourcesFolder);
            EnsureFolder(ScenesFolder);

            AnimatorController screen = EnsureController("UI_Screen", ScreenClips);
            AnimatorController toast = EnsureController("UI_Toast", ToastClips);
            AnimatorController card = EnsureController("UI_PatchCard", CardClips);
            BuildGameUIPrefab(screen, toast, card);
            BuildMainMenuScene();
            Room4Builder.Build();
            Room4Builder.FixSandboxScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[P3AssetBuilder] P3 assets built.");
        }

        [MenuItem("Working as Intended/P3/Add Main Menu To Build Settings")]
        public static void AddMainMenuToBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != MainMenuScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(MainMenuScenePath, true));
            if (scenes.All(s => s.path != MainScenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(MainScenePath, true));
            }

            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[P3AssetBuilder] Build Settings: " + string.Join(", ", scenes.Select(s => s.path)));
        }

        // ---------- Prefab and scene ----------

        static void BuildGameUIPrefab(RuntimeAnimatorController screen, RuntimeAnimatorController toast, RuntimeAnimatorController card)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(GameUIPrefabPath);
            GameObject go = existing != null ? PrefabUtility.LoadPrefabContents(GameUIPrefabPath) : new GameObject("GameUI");
            try
            {
                GameUI ui = go.GetComponent<GameUI>();
                if (ui == null)
                {
                    ui = go.AddComponent<GameUI>();
                }

                var so = new SerializedObject(ui);
                so.FindProperty("screenController").objectReferenceValue = screen;
                so.FindProperty("toastController").objectReferenceValue = toast;
                so.FindProperty("cardController").objectReferenceValue = card;
                // P4's glitch particles, shown in front of the camera while a fake screen is up.
                so.FindProperty("glitchEdgePrefab").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Feedback/Prefabs/FX_FakeScreenGlitch.prefab");
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(go, GameUIPrefabPath);
            }
            finally
            {
                if (existing != null)
                {
                    PrefabUtility.UnloadPrefabContents(go);
                }
                else
                {
                    Object.DestroyImmediate(go);
                }
            }
        }

        static void BuildMainMenuScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            Camera view = cameraObject.AddComponent<Camera>();
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Retro.Desktop;
            cameraObject.AddComponent<AudioListener>();
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            new GameObject("MainMenu").AddComponent<MainMenu>();
            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
        }

        // ---------- Animations ----------

        sealed class ClipSet
        {
            public AnimationClip Hidden, Open, Shown, Close, Glitch;
        }

        static AnimatorController EnsureController(string name, Func<string, ClipSet> makeClips)
        {
            string path = $"{AnimFolder}/{name}.controller";
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (existing != null)
            {
                return existing;
            }

            ClipSet clips = makeClips(name);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Visible", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Glitch", AnimatorControllerParameterType.Trigger);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimatorState hidden = sm.AddState("Hidden", new Vector3(250f, 0f));
            AnimatorState open = sm.AddState("Open", new Vector3(500f, 0f));
            AnimatorState shown = sm.AddState("Shown", new Vector3(750f, 0f));
            AnimatorState close = sm.AddState("Close", new Vector3(500f, 150f));
            AnimatorState glitch = sm.AddState("Glitch", new Vector3(750f, 150f));
            hidden.motion = clips.Hidden;
            open.motion = clips.Open;
            shown.motion = clips.Shown;
            close.motion = clips.Close;
            glitch.motion = clips.Glitch;
            sm.defaultState = hidden;

            Bool(hidden, open, true);
            Exit(open, shown);
            Bool(open, close, false);
            Bool(shown, close, false);
            AnimatorStateTransition toGlitch = shown.AddTransition(glitch);
            toGlitch.hasExitTime = false;
            toGlitch.duration = 0f;
            toGlitch.AddCondition(AnimatorConditionMode.If, 0f, "Glitch");
            Exit(glitch, shown);
            Bool(glitch, close, false);
            Exit(close, hidden);
            Bool(close, open, true);
            return controller;
        }

        static void Bool(AnimatorState from, AnimatorState to, bool value)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = 0f;
            t.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, "Visible");
        }

        static void Exit(AnimatorState from, AnimatorState to)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = 1f;
            t.duration = 0f;
        }

        static ClipSet ScreenClips(string prefix) => new ClipSet
        {
            Hidden = Clip(prefix, "Hidden", 0f, Alpha(0f, 0f), Scale(0f, 0.94f), PosX(0f, 0f)),
            Open = Clip(prefix, "Open", 0.18f, Alpha(0f, 0f, 0.18f, 1f), Scale(0f, 0.94f, 0.18f, 1f), PosX(0f, 0f)),
            Shown = Clip(prefix, "Shown", 0f, Alpha(0f, 1f), Scale(0f, 1f), PosX(0f, 0f)),
            Close = Clip(prefix, "Close", 0.15f, Alpha(0f, 1f, 0.15f, 0f), Scale(0f, 1f, 0.15f, 0.97f), PosX(0f, 0f)),
            Glitch = GlitchClip(prefix)
        };

        static ClipSet CardClips(string prefix) => new ClipSet
        {
            Hidden = Clip(prefix, "Hidden", 0f, Alpha(0f, 0f), Scale(0f, 0.85f), PosX(0f, 0f)),
            Open = Clip(prefix, "Open", 0.22f, Alpha(0f, 0f, 0.12f, 1f), Scale(0f, 0.85f, 0.15f, 1.04f, 0.22f, 1f), PosX(0f, 0f)),
            Shown = Clip(prefix, "Shown", 0f, Alpha(0f, 1f), Scale(0f, 1f), PosX(0f, 0f)),
            Close = Clip(prefix, "Close", 0.12f, Alpha(0f, 1f, 0.12f, 0f), Scale(0f, 1f, 0.12f, 0.9f), PosX(0f, 0f)),
            Glitch = GlitchClip(prefix)
        };

        static ClipSet ToastClips(string prefix) => new ClipSet
        {
            Hidden = Clip(prefix, "Hidden", 0f, Alpha(0f, 0f), Scale(0f, 1f), PosX(0f, 480f)),
            Open = Clip(prefix, "Open", 0.28f, Alpha(0f, 0f, 0.12f, 1f), Scale(0f, 1f), PosX(0f, 480f, 0.2f, -16f, 0.28f, 0f)),
            Shown = Clip(prefix, "Shown", 0f, Alpha(0f, 1f), Scale(0f, 1f), PosX(0f, 0f)),
            Close = Clip(prefix, "Close", 0.25f, Alpha(0f, 1f, 0.25f, 0f), Scale(0f, 1f), PosX(0f, 0f, 0.25f, 480f)),
            Glitch = GlitchClip(prefix)
        };

        static AnimationClip GlitchClip(string prefix) => Clip(prefix, "Glitch", 0.32f,
            Alpha(0f, 1f, 0.05f, 0.55f, 0.1f, 1f, 0.18f, 0.75f, 0.32f, 1f),
            Scale(0f, 1f, 0.06f, 1.02f, 0.12f, 0.99f, 0.32f, 1f),
            PosX(0f, 0f, 0.04f, 18f, 0.09f, -12f, 0.15f, 7f, 0.22f, -3f, 0.32f, 0f));

        // A curve list entry: (path, component type, property, curve)
        readonly struct Track
        {
            public Track(string path, Type type, string property, AnimationCurve curve)
            {
                Path = path;
                Type = type;
                Property = property;
                Curve = curve;
            }

            public readonly string Path;
            public readonly Type Type;
            public readonly string Property;
            public readonly AnimationCurve Curve;
        }

        static Track[] Alpha(params float[] timeValue) => new[] { new Track("", typeof(CanvasGroup), "m_Alpha", Curve(timeValue)) };

        static Track[] Scale(params float[] timeValue) => new[]
        {
            new Track("Window", typeof(RectTransform), "m_LocalScale.x", Curve(timeValue)),
            new Track("Window", typeof(RectTransform), "m_LocalScale.y", Curve(timeValue))
        };

        static Track[] PosX(params float[] timeValue) =>
            new[] { new Track("Window", typeof(RectTransform), "m_AnchoredPosition.x", Curve(timeValue)) };

        static AnimationCurve Curve(float[] timeValue)
        {
            var keys = new List<Keyframe>();
            for (int i = 0; i + 1 < timeValue.Length; i += 2)
            {
                keys.Add(new Keyframe(timeValue[i], timeValue[i + 1]));
            }

            if (keys.Count == 1)
            {
                keys.Add(new Keyframe(1f / 60f, keys[0].value));
            }

            var curve = new AnimationCurve(keys.ToArray());
            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            }

            return curve;
        }

        static AnimationClip Clip(string prefix, string state, float length, params Track[][] tracks)
        {
            string path = $"{AnimFolder}/{prefix}_{state}.anim";
            AssetDatabase.DeleteAsset(path);
            var clip = new AnimationClip { name = $"{prefix}_{state}" };
            foreach (Track track in tracks.SelectMany(t => t))
            {
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(track.Path, track.Type, track.Property), track.Curve);
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
