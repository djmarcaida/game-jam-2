using System;
using KnownIssues.Core;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace KnownIssues.EditorTools
{
    /// <summary>
    /// Creates P1's Animator assets and updates only P1-owned prefabs and Main.unity's EndCap in place,
    /// preserving GUIDs and leaving P2/P3/P4 assets completely untouched.
    /// </summary>
    public static class P1AssetBuilder
    {
        const string AnimationsFolder = "Assets/_Project/Core/UI/Animations";
        const string OpenClipPath = AnimationsFolder + "/SettingsPanel_Open.anim";
        const string CloseClipPath = AnimationsFolder + "/SettingsPanel_Close.anim";
        const string ControllerPath = AnimationsFolder + "/SettingsMenuPanel.controller";

        const string GameSystemsPath = "Assets/_Project/Shared/Prefabs/GameSystems.prefab";
        const string Room1Path = "Assets/_Project/Rooms/Room_v1_0/Room_v1_0.prefab";
        const string Room5Path = "Assets/_Project/Rooms/Room_v2_0/Room_v2_0.prefab";
        const string MainScenePath = "Assets/_Project/Scenes/Main.unity";
        const string FeedbackSystemsPath = "Assets/_Project/Feedback/Prefabs/FeedbackSystems.prefab";

        const string FloorMatPath = "Assets/_Project/Shared/Materials/M_Floor.mat";
        const string WallMatPath = "Assets/_Project/Shared/Materials/M_Wall.mat";
        const string TrimMatPath = "Assets/_Project/Shared/Materials/M_Trim.mat";
        const string AccentMatPath = "Assets/_Project/Shared/Materials/M_Accent.mat";

        const float RoomWidth = 14f;
        const float RoomHeight = 5f;
        const float DoorWidth = 3f;
        const float DoorHeight = 3.5f;
        const float WallThickness = 0.3f;

        [MenuItem("Working as Intended/Apply P1 Core & Room Updates")]
        public static void ApplyAll()
        {
            EnsureFolder(AnimationsFolder);
            RuntimeAnimatorController controller = EnsureSettingsAnimatorController();
            UpdateGameSystems(controller);

            Palette palette = LoadPalette();
            UpdateRoom1(palette);
            UpdateRoom5(palette);
            UpdateMainSceneEndCap();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[P1AssetBuilder] P1 Animator assets, GameSystems, Room_v1_0, Room_v2_0, and Main EndCap updated.");
        }

        static RuntimeAnimatorController EnsureSettingsAnimatorController()
        {
            AnimationClip openClip = EnsureScaleAlphaClip(OpenClipPath, 0.12f, 0.92f, 1f, 0f, 1f);
            AnimationClip closeClip = EnsureScaleAlphaClip(CloseClipPath, 0.10f, 1f, 0.92f, 1f, 0f);

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller != null && HasExpectedAnimatorStates(controller, openClip, closeClip))
            {
                return controller;
            }

            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }
            else
            {
                // Rebuild state machine cleanly in place so the controller GUID stays intact.
                AnimatorStateMachine sm = controller.layers[0].stateMachine;
                foreach (ChildAnimatorState state in sm.states)
                {
                    sm.RemoveState(state.state);
                }

                for (int i = controller.parameters.Length - 1; i >= 0; i--)
                {
                    controller.RemoveParameter(i);
                }
            }

            controller.AddParameter("IsOpen", AnimatorControllerParameterType.Bool);
            AnimatorStateMachine rootSm = controller.layers[0].stateMachine;

            AnimatorState closedState = rootSm.AddState("Closed");
            rootSm.defaultState = closedState;

            AnimatorState openState = rootSm.AddState("Open");
            openState.motion = openClip;

            AnimatorState closingState = rootSm.AddState("Closing");
            closingState.motion = closeClip;

            AddBoolTransition(closedState, openState, "IsOpen", true);
            AddBoolTransition(openState, closingState, "IsOpen", false);
            AddBoolTransition(closingState, openState, "IsOpen", true);

            EditorUtility.SetDirty(controller);
            return controller;
        }

        static bool HasExpectedAnimatorStates(AnimatorController controller, AnimationClip openClip, AnimationClip closeClip)
        {
            if (controller.layers.Length == 0 || controller.parameters.Length != 1 || controller.parameters[0].name != "IsOpen")
            {
                return false;
            }

            AnimatorState open = null;
            AnimatorState closing = null;
            bool hasClosed = false;
            foreach (ChildAnimatorState child in controller.layers[0].stateMachine.states)
            {
                if (child.state.name == "Closed") hasClosed = true;
                else if (child.state.name == "Open") open = child.state;
                else if (child.state.name == "Closing") closing = child.state;
            }

            if (!hasClosed || open == null || closing == null)
            {
                return false;
            }

            if (open.motion != openClip || closing.motion != closeClip)
            {
                open.motion = openClip;
                closing.motion = closeClip;
                EditorUtility.SetDirty(controller);
            }

            return true;
        }

        static AnimationClip EnsureScaleAlphaClip(string path, float duration, float startScale, float endScale,
            float startAlpha, float endAlpha)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool isNew = clip == null;
            if (isNew)
            {
                clip = new AnimationClip();
            }
            else
            {
                clip.ClearCurves();
            }

            clip.SetCurve("", typeof(RectTransform), "m_LocalScale.x", AnimationCurve.EaseInOut(0f, startScale, duration, endScale));
            clip.SetCurve("", typeof(RectTransform), "m_LocalScale.y", AnimationCurve.EaseInOut(0f, startScale, duration, endScale));
            clip.SetCurve("", typeof(RectTransform), "m_LocalScale.z", AnimationCurve.Constant(0f, duration, 1f));
            clip.SetCurve("", typeof(CanvasGroup), "m_Alpha", AnimationCurve.EaseInOut(0f, startAlpha, duration, endAlpha));

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            if (isNew)
            {
                AssetDatabase.CreateAsset(clip, path);
            }
            else
            {
                EditorUtility.SetDirty(clip);
            }

            return clip;
        }

        static void AddBoolTransition(AnimatorState from, AnimatorState to, string param, bool value)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = 0f;
            t.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, param);
        }

        static void UpdateGameSystems(RuntimeAnimatorController controller)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(GameSystemsPath);
            try
            {
                Transform eventSystem = root.transform.Find("EventSystem");
                if (eventSystem != null && eventSystem.GetComponent<CoreUIInputConfigurator>() == null)
                {
                    eventSystem.gameObject.AddComponent<CoreUIInputConfigurator>();
                }

                SettingsMenu menu = root.GetComponent<SettingsMenu>();
                if (menu != null)
                {
                    menu.ConfigureAnimator(controller);
                }

                PrefabUtility.SaveAsPrefabAsset(root, GameSystemsPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void UpdateRoom1(Palette palette)
        {
            const float length = 18f;
            GameObject root = PrefabUtility.LoadPrefabContents(Room1Path);
            try
            {
                ClearChildren(root.transform);
                ConfigureRoomBounds(root, length);

                Transform geo = Child(root.transform, "Geometry");
                BuildOuterShell(geo, palette, length);

                // Floor split by a dark pit containing floating platforms, followed by a high exit ledge.
                Block(geo, "Floor_Entry", new Vector3(0f, -0.1f, 2.75f), new Vector3(RoomWidth, 0.2f, 5.5f), palette.Floor, true);
                Block(geo, "Platform_1", new Vector3(-2.0f, -0.05f, 7.2f), new Vector3(2.8f, 0.25f, 2.0f), palette.Accent, true);
                Block(geo, "Platform_2", new Vector3(1.6f, 0.05f, 9.4f), new Vector3(2.8f, 0.25f, 2.0f), palette.Accent, true);
                Block(geo, "Platform_3", new Vector3(-0.8f, 0.15f, 11.4f), new Vector3(3.0f, 0.25f, 2.0f), palette.Accent, true);
                Block(geo, "Floor_Mid", new Vector3(0f, -0.1f, 15.25f), new Vector3(RoomWidth, 0.2f, 5.5f), palette.Floor, true);

                // Requires raising Jump Height above default (~1.04m) to climb onto the 1.75m ledge.
                Block(geo, "HighLedge", new Vector3(0f, 0.875f, 14.8f), new Vector3(RoomWidth, 1.75f, 1.8f), palette.Trim, true);

                // Retro desktop window trim along side walls for visual identity.
                Block(geo, "Trim_Left_Upper", new Vector3(-6.9f, 3.8f, 9f), new Vector3(0.15f, 0.3f, 16f), palette.Trim, true);
                Block(geo, "Trim_Right_Upper", new Vector3(6.9f, 3.8f, 9f), new Vector3(0.15f, 0.3f, 16f), palette.Trim, true);

                Transform respawn = Child(root.transform, "RespawnPoint");
                respawn.localPosition = new Vector3(0f, 0.05f, 1.5f);

                BuildKillVolume(root.transform, length);
                BuildPedestal(root.transform, palette, new Vector3(-2.6f, 0.55f, 3.0f), withSpotLight: true);

                Transform lightsGroup = Child(root.transform, "Lights");
                var lights = new[]
                {
                    CreatePointLight(lightsGroup, "Light_Entry", new Vector3(0f, RoomHeight - 0.6f, 4.0f), 15f, 0.05f),
                    CreatePointLight(lightsGroup, "Light_Pit", new Vector3(0f, RoomHeight - 0.6f, 9.2f), 15f, 0.05f),
                    CreatePointLight(lightsGroup, "Light_Ledge", new Vector3(0f, RoomHeight - 0.6f, 14.8f), 15f, 0.05f),
                };
                Block(lightsGroup, "LightFixture_Pit", new Vector3(0f, RoomHeight - 0.15f, 9.2f), new Vector3(1.2f, 0.15f, 1.2f), palette.Accent, true);

                LightKnob lightKnob = lightsGroup.gameObject.AddComponent<LightKnob>();
                lightKnob.Configure(lights, 0.05f, 10f);
                lightKnob.ConfigureFeedbackPoint(lights[1].transform, "Intensity of Room 1 ceiling lights.");

                PlayerJumpKnob jumpKnob = Child(root.transform, "JumpKnob").gameObject.AddComponent<PlayerJumpKnob>();
                jumpKnob.ConfigureFeedbackPoint(null, "Player jump height, 0.8 m to 2.4 m.");

                var note = new PatchNote("v1.0", "Fresh Install",
                    new[] { "Added: Settings menu. Press Esc or Tab to open it." },
                    new[] { "None." },
                    unlocksSettings: true);

                RoomController room = root.GetComponent<RoomController>();
                room.Configure("v1.0", "Fresh Install", new Color(0.16f, 0.62f, 0.62f), note, ConventionBreak.None, respawn, new[]
                {
                    SettingBinding.Slider("Brightness", lightKnob, 0.05f, honest: true),
                    SettingBinding.Slider("Jump Height", jumpKnob, 0.15f, honest: true),
                });
                room.ConfigureReset(false, null);
                room.ConfigureToast("Everything is working as intended.");

                PrefabUtility.SaveAsPrefabAsset(root, Room1Path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void UpdateRoom5(Palette palette)
        {
            const float length = 26f;
            const float arenaLength = 16f;
            const float corridorWidth = 6.4f;

            GameObject root = PrefabUtility.LoadPrefabContents(Room5Path);
            try
            {
                ClearChildren(root.transform);
                ConfigureRoomBounds(root, length);

                Transform geo = Child(root.transform, "Geometry");
                BuildOuterShell(geo, palette, arenaLength);

                // Main arena (z = 0..16)
                Block(geo, "Floor_Arena", new Vector3(0f, -0.1f, arenaLength / 2f), new Vector3(RoomWidth, 0.2f, arenaLength), palette.Floor, true);
                Block(geo, "Pillar_Left", new Vector3(-3.2f, 1.5f, 8.5f), new Vector3(1.5f, 3.0f, 1.5f), palette.Trim, true);
                Block(geo, "Pillar_Right", new Vector3(3.2f, 1.5f, 8.5f), new Vector3(1.5f, 3.0f, 1.5f), palette.Trim, true);

                // Dividing wall at z = 16 with doorway to fake credits corridor
                float sideWidth = (RoomWidth - DoorWidth) / 2f;
                Block(geo, "Divider_Left", new Vector3(-(DoorWidth / 2f + sideWidth / 2f), RoomHeight / 2f, arenaLength), new Vector3(sideWidth, RoomHeight, WallThickness), palette.Wall, true);
                Block(geo, "Divider_Right", new Vector3(DoorWidth / 2f + sideWidth / 2f, RoomHeight / 2f, arenaLength), new Vector3(sideWidth, RoomHeight, WallThickness), palette.Wall, true);
                Block(geo, "Divider_Lintel", new Vector3(0f, (DoorHeight + RoomHeight) / 2f, arenaLength), new Vector3(DoorWidth, RoomHeight - DoorHeight, WallThickness), palette.Trim, true);

                // Credits corridor (z = 16..26)
                float corridorCenterZ = 21f;
                float corridorLength = length - arenaLength;
                Block(geo, "Floor_Corridor", new Vector3(0f, -0.1f, corridorCenterZ), new Vector3(corridorWidth, 0.2f, corridorLength), palette.Floor, true);
                Block(geo, "Corridor_Ceiling", new Vector3(0f, RoomHeight + 0.1f, corridorCenterZ), new Vector3(corridorWidth, 0.2f, corridorLength), palette.Wall, true);
                Block(geo, "Corridor_Wall_Left", new Vector3(-(corridorWidth / 2f + WallThickness / 2f), RoomHeight / 2f, corridorCenterZ), new Vector3(WallThickness, RoomHeight, corridorLength), palette.Wall, true);
                Block(geo, "Corridor_Wall_Right", new Vector3(corridorWidth / 2f + WallThickness / 2f, RoomHeight / 2f, corridorCenterZ), new Vector3(WallThickness, RoomHeight, corridorLength), palette.Wall, true);

                // Exit door opened by Reset to Default confirmation
                Transform doorPivot = Child(root.transform, "ResetExitDoorPivot");
                doorPivot.localPosition = new Vector3(0f, 1.75f, arenaLength);
                GameObject doorMesh = Block(doorPivot, "ResetExitDoor", Vector3.zero, new Vector3(DoorWidth, DoorHeight, 0.35f), palette.Accent, false);
                Transform doorFeedback = Child(root.transform, "ResetDoorFeedbackPoint");
                doorFeedback.localPosition = new Vector3(0f, 1.8f, arenaLength - 0.4f);

                TransformKnob resetDoorKnob = doorPivot.gameObject.AddComponent<TransformKnob>();
                resetDoorKnob.Configure(doorPivot, new Vector3(0f, 1.75f, arenaLength), new Vector3(0f, 5.15f, arenaLength), Vector3.zero, Vector3.zero, 1.0f);
                resetDoorKnob.ConfigureFeedbackPoint(doorFeedback, "Opens Room 5 exit door when Reset to Default is confirmed.");

                Transform respawn = Child(root.transform, "RespawnPoint");
                respawn.localPosition = new Vector3(0f, 0.05f, 1.5f);

                BuildKillVolume(root.transform, length);
                BuildPedestal(root.transform, palette, new Vector3(-4.0f, 0.55f, 2.8f), withSpotLight: false);

                // Arena & corridor lighting + decoy knobs
                Transform arenaLightsGroup = Child(root.transform, "ArenaLights");
                var arenaLights = new[]
                {
                    CreatePointLight(arenaLightsGroup, "ArenaLight_A", new Vector3(-3.5f, RoomHeight - 0.6f, 6.0f), 14f, 3.5f),
                    CreatePointLight(arenaLightsGroup, "ArenaLight_B", new Vector3(3.5f, RoomHeight - 0.6f, 12.0f), 14f, 3.5f),
                };
                LightKnob arenaLightsKnob = arenaLightsGroup.gameObject.AddComponent<LightKnob>();
                arenaLightsKnob.Configure(arenaLights, 0.8f, 7f);
                arenaLightsKnob.ConfigureFeedbackPoint(arenaLights[1].transform, "Decoy: arena light intensity.");

                Transform beaconGroup = Child(root.transform, "DecoyBeacon");
                beaconGroup.localPosition = new Vector3(0f, RoomHeight - 0.4f, 8.0f);
                Block(beaconGroup, "BeaconFixture", Vector3.zero, new Vector3(0.6f, 0.25f, 0.6f), palette.Accent, true);
                Light beaconLight = CreatePointLight(beaconGroup, "BeaconLight", new Vector3(0f, -0.3f, 0f), 10f, 0.2f);
                LightKnob decoyBeaconKnob = beaconGroup.gameObject.AddComponent<LightKnob>();
                decoyBeaconKnob.Configure(new[] { beaconLight }, 0.2f, 8f);
                decoyBeaconKnob.ConfigureFeedbackPoint(beaconGroup, "Decoy: ceiling beacon intensity.");

                PlayerFovKnob decoyFovKnob = Child(root.transform, "DecoyFovKnob").gameObject.AddComponent<PlayerFovKnob>();
                decoyFovKnob.ConfigureFeedbackPoint(null, "Decoy: player field of view.");

                PlayerJumpKnob decoyJumpKnob = Child(root.transform, "DecoyJumpKnob").gameObject.AddComponent<PlayerJumpKnob>();
                decoyJumpKnob.ConfigureFeedbackPoint(null, "Decoy: player jump height.");

                // Integration sockets for P2 bots (dropped in at Integration Freeze)
                Transform sockets = Child(root.transform, "IntegrationSockets");
                Child(sockets, "BotSpawn_A").localPosition = new Vector3(4.5f, 0.05f, 12.5f);
                Child(sockets, "BotSpawn_B").localPosition = new Vector3(-4.5f, 0.05f, 12.5f);

                // Corridor lighting, fake victory trigger, and real exit terminal
                Transform corridorLights = Child(root.transform, "CorridorLights");
                CreatePointLight(corridorLights, "CorridorLight_1", new Vector3(0f, RoomHeight - 0.6f, 19.5f), 10f, 3f);
                CreatePointLight(corridorLights, "CorridorLight_2", new Vector3(0f, RoomHeight - 0.6f, 24.0f), 10f, 4f);

                Transform fakeVictory = Child(root.transform, "FakeVictoryTrigger");
                fakeVictory.localPosition = new Vector3(0f, RoomHeight / 2f, 18.5f);
                BoxCollider fakeCol = fakeVictory.gameObject.AddComponent<BoxCollider>();
                fakeCol.isTrigger = true;
                fakeCol.size = new Vector3(corridorWidth, RoomHeight, 2f);
                fakeVictory.gameObject.AddComponent<FakeScreenRelay>().Configure(FakeScreenType.Victory, true);

                GameObject terminalBase = Block(root.transform, "RealExitTerminal", new Vector3(0f, 0.6f, 24.4f), new Vector3(1.2f, 1.2f, 0.8f), palette.Trim, false);
                Block(terminalBase.transform, "TerminalScreen", new Vector3(0f, 0.65f, 0f), new Vector3(0.9f, 0.6f, 0.2f), palette.Accent, false);
                Transform terminalAnchor = Child(terminalBase.transform, "PromptAnchor");
                terminalAnchor.localPosition = new Vector3(0f, 1.0f, -0.3f);
                terminalBase.AddComponent<LevelExitTerminal>().Configure("Shut down build", terminalAnchor);

                Transform backupExit = Child(root.transform, "CorridorLevelExit");
                backupExit.localPosition = new Vector3(0f, RoomHeight / 2f, 25.4f);
                BoxCollider exitCol = backupExit.gameObject.AddComponent<BoxCollider>();
                exitCol.isTrigger = true;
                exitCol.size = new Vector3(corridorWidth, RoomHeight, 1.2f);
                backupExit.gameObject.AddComponent<LevelExit>();

                var note = new PatchNote("v2.0", "Known Issues: None",
                    new[] { "All known issues fixed." },
                    new[] { "Reset to Default does more than it says." },
                    unlocksSettings: false);

                const ConventionBreak allBreaks =
                    ConventionBreak.InvertedToggles |
                    ConventionBreak.InvertedIntegrityBar |
                    ConventionBreak.SwappedColors |
                    ConventionBreak.WrongInteractPrompt |
                    ConventionBreak.InvertedMenuNavigation;

                RoomController room = root.GetComponent<RoomController>();
                room.Configure("v2.0", "Known Issues: None", new Color(0.2f, 0.5f, 0.85f), note, allBreaks, respawn, new[]
                {
                    SettingBinding.Toggle("Door Lock", decoyBeaconKnob, false, honest: false),
                    SettingBinding.Slider("Bot Speed", decoyFovKnob, 0.45f, honest: false),
                    SettingBinding.Dropdown("Security Override", arenaLightsKnob, new[] { "Disabled", "Standard", "Maximum" }, new[] { 0.2f, 0.6f, 1.0f }, 0, honest: false),
                    SettingBinding.Slider("Gravity", decoyJumpKnob, 0.3f, honest: false),
                });
                room.ConfigureReset(true, resetDoorKnob);
                room.ConfigureToast("Everything is working as intended.");

                PrefabUtility.SaveAsPrefabAsset(root, Room5Path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void UpdateMainSceneEndCap()
        {
            Scene scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            GameObject level = GameObject.Find("Level");
            if (level == null)
            {
                return;
            }

            Transform room5 = level.transform.Find("Room_v2_0");
            if (room5 == null || !room5.TryGetComponent(out RoomController room5Controller))
            {
                return;
            }

            float endZ = room5.localPosition.z + room5Controller.RoomLength;
            Transform endCap = level.transform.Find("EndCap");
            if (endCap != null)
            {
                endCap.localPosition = new Vector3(0f, RoomHeight / 2f, endZ);
                endCap.localScale = new Vector3(RoomWidth + 2f * WallThickness, RoomHeight, WallThickness);
            }

            Transform levelExit = level.transform.Find("LevelExit");
            if (levelExit != null)
            {
                levelExit.localPosition = new Vector3(0f, RoomHeight / 2f, endZ - 1f);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        [MenuItem("Working as Intended/Integrate FeedbackSystems into Main")]
        public static void IntegrateFeedbackSystemsIntoMain()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FeedbackSystemsPath);
            if (prefab == null)
            {
                throw new InvalidOperationException($"FeedbackSystems prefab not found at {FeedbackSystemsPath}.");
            }

            Scene scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            if (GameObject.Find("FeedbackSystems") == null)
            {
                PrefabUtility.InstantiatePrefab(prefab, scene);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[P1AssetBuilder] Added FeedbackSystems.prefab to Main.unity.");
            }
            else
            {
                Debug.Log("[P1AssetBuilder] FeedbackSystems already present in Main.unity.");
            }
        }

        static void BuildOuterShell(Transform geometry, Palette palette, float length)
        {
            float halfWidth = RoomWidth / 2f;
            float sideWidth = (RoomWidth - DoorWidth) / 2f;
            Block(geometry, "Ceiling", new Vector3(0f, RoomHeight + 0.1f, length / 2f), new Vector3(RoomWidth, 0.2f, length), palette.Wall, true);
            Block(geometry, "Wall_Left", new Vector3(-(halfWidth + WallThickness / 2f), RoomHeight / 2f, length / 2f), new Vector3(WallThickness, RoomHeight, length), palette.Wall, true);
            Block(geometry, "Wall_Right", new Vector3(halfWidth + WallThickness / 2f, RoomHeight / 2f, length / 2f), new Vector3(WallThickness, RoomHeight, length), palette.Wall, true);
            Block(geometry, "EntryWall_Left", new Vector3(-(DoorWidth / 2f + sideWidth / 2f), RoomHeight / 2f, 0f), new Vector3(sideWidth, RoomHeight, WallThickness), palette.Wall, true);
            Block(geometry, "EntryWall_Right", new Vector3(DoorWidth / 2f + sideWidth / 2f, RoomHeight / 2f, 0f), new Vector3(sideWidth, RoomHeight, WallThickness), palette.Wall, true);
            Block(geometry, "EntryWall_Lintel", new Vector3(0f, (DoorHeight + RoomHeight) / 2f, 0f), new Vector3(DoorWidth, RoomHeight - DoorHeight, WallThickness), palette.Trim, true);
        }

        static void BuildKillVolume(Transform root, float length)
        {
            Transform killTransform = Child(root, "PitKillVolume");
            killTransform.localPosition = new Vector3(0f, -4.5f, length / 2f);
            BoxCollider killCol = killTransform.gameObject.AddComponent<BoxCollider>();
            killCol.size = new Vector3(RoomWidth, 2f, length);
            killCol.isTrigger = true;
            killTransform.gameObject.AddComponent<KillVolume>();
        }

        static void BuildPedestal(Transform root, Palette palette, Vector3 position, bool withSpotLight)
        {
            GameObject pedestal = Block(root, "PatchNotePedestal", position, new Vector3(0.7f, 1.1f, 0.7f), palette.Trim, false);
            pedestal.AddComponent<PatchNotePickup>();
            GameObject card = Block(pedestal.transform, "PatchNoteCard", new Vector3(0f, 0.527f, 0f), new Vector3(0.714f, 0.036f, 0.514f), palette.Accent, false);
            card.name = "PatchNoteCard";

            if (withSpotLight)
            {
                CreatePointLight(root, "PedestalGuideLight", position + new Vector3(0f, 2.0f, 0f), 4.5f, 1.6f);
            }
        }

        static void ConfigureRoomBounds(GameObject root, float length)
        {
            BoxCollider bounds = root.GetComponent<BoxCollider>();
            bounds.isTrigger = true;
            bounds.center = new Vector3(0f, RoomHeight / 2f, length / 2f);
            bounds.size = new Vector3(RoomWidth - 0.1f, RoomHeight, length);
        }

        static void ClearChildren(Transform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(root.GetChild(i).gameObject);
            }
        }

        static Light CreatePointLight(Transform parent, string lightName, Vector3 position, float range, float intensity)
        {
            Transform t = Child(parent, lightName);
            t.localPosition = position;
            Light l = t.gameObject.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = range;
            l.color = new Color(1f, 0.96f, 0.88f);
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        static Transform Child(Transform parent, string childName)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static GameObject Block(Transform parent, string blockName, Vector3 center, Vector3 size, Material material, bool isStatic)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = blockName;
            block.transform.SetParent(parent, false);
            block.transform.localPosition = center;
            block.transform.localScale = size;
            block.GetComponent<MeshRenderer>().sharedMaterial = material;
            block.isStatic = isStatic;
            return block;
        }

        static Palette LoadPalette() => new Palette(
            LoadMaterial(FloorMatPath),
            LoadMaterial(WallMatPath),
            LoadMaterial(TrimMatPath),
            LoadMaterial(AccentMatPath));

        static Material LoadMaterial(string path)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                throw new InvalidOperationException($"Required shared material missing at {path}.");
            }

            return mat;
        }

        static void EnsureFolder(string path)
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

        readonly struct Palette
        {
            public Palette(Material floor, Material wall, Material trim, Material accent)
            {
                Floor = floor;
                Wall = wall;
                Trim = trim;
                Accent = accent;
            }

            public Material Floor { get; }
            public Material Wall { get; }
            public Material Trim { get; }
            public Material Accent { get; }
        }
    }
}
