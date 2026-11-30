using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KnownIssues.Bots.EditorTools
{
    /// <summary>
    /// Generates the bot and door animation clips and controllers. Clips animate child transforms only
    /// (the bot's "Rig", the door's two panels), never the root, so there is no root motion.
    /// Clips are updated in place; controllers are regenerated from scratch on every run.
    /// </summary>
    internal static class AnimationAssets
    {
        public const string Folder = "Assets/_Project/Bots/Animation";
        public const string BotControllerPath = Folder + "/Bot.controller";
        public const string DoorControllerPath = Folder + "/Door.controller";

        public const string RigPath = "Rig";
        public const string PanelLeftPath = "PanelLeft";
        public const string PanelRightPath = "PanelRight";

        // Door panel poses (local to the Door object). Panels slide sideways into the wall pockets.
        public static readonly Vector3 PanelLeftClosed = new Vector3(-0.75f, 1.75f, -0.3f);
        public static readonly Vector3 PanelRightClosed = new Vector3(0.75f, 1.75f, -0.3f);
        public static readonly Vector3 PanelLeftOpen = new Vector3(-2.3f, 1.75f, -0.3f);
        public static readonly Vector3 PanelRightOpen = new Vector3(2.3f, 1.75f, -0.3f);
        public const float DoorTravelSeconds = 0.7f;

        public static AnimatorController BuildBotController()
        {
            BuildUtil.EnsureFolder(Folder);

            // Bob height, lean (deg), sway (deg), scan yaw (deg), cycle length (s), steps per cycle.
            AnimationClip idle = BodyClip("Bot_Idle", 2.0f, 1, 0.025f, 0f, 0.6f, 0f);
            AnimationClip move = BodyClip("Bot_Move", 0.6f, 2, 0.05f, 5f, 2f, 0f);
            AnimationClip alert = BodyClip("Bot_Alert", 0.5f, 2, 0.03f, 9f, 0f, 6f);
            AnimationClip sprint = BodyClip("Bot_Sprint", 0.4f, 2, 0.085f, 13f, 3f, 0f);

            AnimatorController controller = RecreateController(BotControllerPath);
            controller.AddParameter(BotController.AnimatorSpeedParam, AnimatorControllerParameterType.Float);
            controller.AddParameter(BotController.AnimatorChasingParam, AnimatorControllerParameterType.Bool);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            // Patrol and Return: the bob rate follows the real agent speed (Hard 1.5, Normal 4, Easy 6.5 m/s).
            AnimatorState locomotion = controller.CreateBlendTreeInController("Locomotion", out BlendTree walkTree, 0);
            ConfigureTree(walkTree, "Locomotion",
                (idle, 0f, 1f), (move, 1.5f, 1f), (move, 4f, 1.6f), (move, 6.5f, 2.2f));

            // Chase: forward lean and a faster, heavier stride (chase speeds 2.25, 6, 9.75 m/s).
            AnimatorState chase = controller.CreateBlendTreeInController("Chase", out BlendTree chaseTree, 0);
            ConfigureTree(chaseTree, "Chase",
                (alert, 0f, 1f), (sprint, 2.25f, 1f), (sprint, 6f, 1.5f), (sprint, 9.75f, 2f));

            machine.defaultState = locomotion;
            Transition(locomotion, chase, BotController.AnimatorChasingParam, true, 0.12f);
            Transition(chase, locomotion, BotController.AnimatorChasingParam, false, 0.3f);
            EditorUtility.SetDirty(controller);
            return controller;
        }

        public static AnimatorController BuildDoorController()
        {
            BuildUtil.EnsureFolder(Folder);
            AnimationClip closed = PoseClip("Door_Closed", PanelLeftClosed, PanelRightClosed);
            AnimationClip open = PoseClip("Door_Open", PanelLeftOpen, PanelRightOpen);

            AnimatorController controller = RecreateController(DoorControllerPath);
            controller.AddParameter(Door.AnimatorOpenParam, AnimatorControllerParameterType.Bool);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState closedState = machine.AddState("Closed");
            closedState.motion = closed;
            AnimatorState openState = machine.AddState("Open");
            openState.motion = open;
            machine.defaultState = closedState;

            // Blending between the two poses is the slide. Destination interruption lets a door that is
            // still opening turn around and close (and the other way round) without snapping.
            Transition(closedState, openState, Door.AnimatorOpenParam, true, DoorTravelSeconds);
            Transition(openState, closedState, Door.AnimatorOpenParam, false, DoorTravelSeconds);
            EditorUtility.SetDirty(controller);
            return controller;
        }

        /// <summary>
        /// Returns an empty controller with one "Base Layer" at <paramref name="path"/>. An existing controller is
        /// emptied in place (parameters, layers and every sub-asset removed) so its GUID survives the rebuild.
        /// </summary>
        static AnimatorController RecreateController(string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (existing == null)
            {
                if (AssetDatabase.LoadMainAssetAtPath(path) != null)
                {
                    throw new InvalidOperationException($"{path} exists but is not an AnimatorController.");
                }

                return AnimatorController.CreateAnimatorControllerAtPath(path);
            }

            existing.layers = Array.Empty<AnimatorControllerLayer>();
            existing.parameters = Array.Empty<AnimatorControllerParameter>();
            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (sub != null && sub != existing)
                {
                    Object.DestroyImmediate(sub, true);
                }
            }

            existing.AddLayer("Base Layer");
            AnimatorStateMachine machine = existing.layers[0].stateMachine;
            if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(machine)))
            {
                machine.hideFlags = HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(machine, path);
            }

            EditorUtility.SetDirty(existing);
            return existing;
        }

        static void ConfigureTree(BlendTree tree, string treeName, params (AnimationClip clip, float threshold, float timeScale)[] children)
        {
            tree.name = treeName;
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = BotController.AnimatorSpeedParam;
            tree.useAutomaticThresholds = false;
            foreach (var (clip, threshold, _) in children)
            {
                tree.AddChild(clip, threshold);
            }

            ChildMotion[] motions = tree.children;
            for (int i = 0; i < motions.Length; i++)
            {
                motions[i].timeScale = children[i].timeScale;
            }

            tree.children = motions;
            EditorUtility.SetDirty(tree);
        }

        static void Transition(AnimatorState from, AnimatorState to, string parameter, bool whenTrue, float seconds)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = seconds;
            transition.interruptionSource = TransitionInterruptionSource.Destination;
            transition.AddCondition(whenTrue ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, parameter);
        }

        /// <summary>
        /// A looping body clip on the Rig: <paramref name="steps"/> bobs per cycle, a constant forward
        /// lean, a side sway once per step pair and an optional yaw scan.
        /// </summary>
        static AnimationClip BodyClip(string clipName, float length, int steps, float bob, float lean, float sway, float scan)
        {
            AnimationClip clip = LoadOrCreateClip(clipName);
            const int samples = 8;
            var posY = new AnimationCurve();
            var rotX = new AnimationCurve();
            var rotY = new AnimationCurve();
            var rotZ = new AnimationCurve();
            for (int i = 0; i <= samples; i++)
            {
                float t = i / (float)samples;
                float time = t * length;
                float stepPhase = t * steps * Mathf.PI * 2f;
                posY.AddKey(time, bob * 0.5f * (1f - Mathf.Cos(stepPhase)));
                rotX.AddKey(time, lean);
                rotY.AddKey(time, scan * Mathf.Sin(t * Mathf.PI * 2f));
                rotZ.AddKey(time, sway * Mathf.Sin(t * Mathf.PI * 2f));
            }

            Smooth(posY);
            Smooth(rotY);
            Smooth(rotZ);
            SetCurve(clip, RigPath, "m_LocalPosition.x", AnimationCurve.Constant(0f, length, 0f));
            SetCurve(clip, RigPath, "m_LocalPosition.y", posY);
            SetCurve(clip, RigPath, "m_LocalPosition.z", AnimationCurve.Constant(0f, length, 0f));
            SetCurve(clip, RigPath, "localEulerAnglesRaw.x", rotX);
            SetCurve(clip, RigPath, "localEulerAnglesRaw.y", rotY);
            SetCurve(clip, RigPath, "localEulerAnglesRaw.z", rotZ);
            SetLoop(clip, true);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        static AnimationClip PoseClip(string clipName, Vector3 left, Vector3 right)
        {
            AnimationClip clip = LoadOrCreateClip(clipName);
            const float length = 0.5f;
            SetPosition(clip, PanelLeftPath, left, length);
            SetPosition(clip, PanelRightPath, right, length);
            SetLoop(clip, false);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        static void SetPosition(AnimationClip clip, string path, Vector3 position, float length)
        {
            SetCurve(clip, path, "m_LocalPosition.x", AnimationCurve.Constant(0f, length, position.x));
            SetCurve(clip, path, "m_LocalPosition.y", AnimationCurve.Constant(0f, length, position.y));
            SetCurve(clip, path, "m_LocalPosition.z", AnimationCurve.Constant(0f, length, position.z));
        }

        static AnimationClip LoadOrCreateClip(string clipName)
        {
            string path = $"{Folder}/{clipName}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip { name = clipName };
                AssetDatabase.CreateAsset(clip, path);
            }
            else
            {
                clip.ClearCurves();
            }

            clip.frameRate = 60f;
            return clip;
        }

        static void SetCurve(AnimationClip clip, string path, string property, AnimationCurve curve) =>
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), property), curve);

        static void SetLoop(AnimationClip clip, bool loop)
        {
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.loopBlend = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
        }

        static void Smooth(AnimationCurve curve)
        {
            for (int i = 0; i < curve.length; i++)
            {
                curve.SmoothTangents(i, 0f);
            }
        }
    }
}
