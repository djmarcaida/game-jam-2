using System;
using System.Collections.Generic;
using KnownIssues.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace KnownIssues.EditorTools
{
    /// <summary>
    /// Creates the scaffold: shared materials and prefabs, one placeholder prefab per room, Main.unity and
    /// one sandbox scene per owner. It only creates assets that are missing, so running it again never
    /// overwrites anyone's work. Menu: Working as Intended > Create Missing Scaffold Assets.
    /// </summary>
    public static class ScaffoldBuilder
    {
        const string ProjectRoot = "Assets/_Project";
        const string SharedPrefabs = ProjectRoot + "/Shared/Prefabs";
        const string SharedMaterials = ProjectRoot + "/Shared/Materials";
        const string RoomsFolder = ProjectRoot + "/Rooms";
        const string ScenesFolder = ProjectRoot + "/Scenes";
        const string SandboxFolder = ScenesFolder + "/Sandbox";
        const string MainScenePath = ScenesFolder + "/Main.unity";
        const string VolumeProfilePath = "Assets/Settings/SampleSceneProfile.asset";

        // Every room shares this footprint so P1 can chain them without edits (see docs/PLAN.md).
        const float RoomWidth = 14f;
        const float RoomHeight = 5f;
        const float RoomLength = 18f;
        const float DoorWidth = 3f;
        const float DoorHeight = 3.5f;
        const float WallThickness = 0.3f;

        // Template obstacles: a pit crossed by a drawbridge, then a step that needs a higher jump.
        const float PitStart = 7f;
        const float PitEnd = 10f;
        const float StepHeight = 1.9f;
        const float StepCenterZ = 14f;

        static readonly RoomSpec[] Rooms =
        {
            new RoomSpec("Room_v1_0", "v1.0", "Fresh Install", new Color(0.16f, 0.62f, 0.62f),
                new[] { "Added: Settings menu. Press Esc or Tab to open it." },
                new[] { "None." },
                true, ConventionBreak.None),
            new RoomSpec("Room_v1_1", "v1.1", "Relabelled", new Color(0.85f, 0.6f, 0.15f),
                new[] { "Settings labels rewritten for clarity." },
                new[] { "Some labels describe a different setting." },
                false, ConventionBreak.InvertedToggles),
            new RoomSpec("Room_v1_2", "v1.2", "Security Update", new Color(0.75f, 0.25f, 0.2f),
                new[] { "Security bots added for your protection.", "Difficulty: Easy makes bots slower." },
                new[] { "Difficulty labels may be reversed.", "Bots follow regional settings." },
                false, ConventionBreak.InvertedIntegrityBar | ConventionBreak.SwappedColors),
            new RoomSpec("Room_v1_3", "v1.3", "Stability Patch", new Color(0.5f, 0.3f, 0.7f),
                new[] { "Fixed a bug where the game paused on its own." },
                new[] { "The game may pause on its own.", "Game Over may be shown in error." },
                false, ConventionBreak.WrongInteractPrompt | ConventionBreak.InvertedMenuNavigation),
            new RoomSpec("Room_v2_0", "v2.0", "Known Issues: None", new Color(0.2f, 0.5f, 0.85f),
                new[] { "All known issues fixed." },
                new[] { "Reset to Default does more than it says." },
                false, ConventionBreak.InvertedToggles | ConventionBreak.InvertedIntegrityBar | ConventionBreak.SwappedColors
                       | ConventionBreak.WrongInteractPrompt | ConventionBreak.InvertedMenuNavigation),
        };

        static readonly (string scene, string room)[] Sandboxes =
        {
            ("Sandbox_P1_Core", "Room_v1_0"),
            ("Sandbox_P2_Bots", "Room_v1_2"),
            ("Sandbox_P3_UI", "Room_v1_3"),
            ("Sandbox_P4_Feedback", "Room_v1_1"),
        };

        [MenuItem("Working as Intended/Create Missing Scaffold Assets")]
        public static void BuildAll()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EnsureFolders();
            Palette palette = EnsurePalette();
            GameObject player = EnsurePrefab($"{SharedPrefabs}/Player.prefab", BuildPlayer);
            GameObject systems = EnsurePrefab($"{SharedPrefabs}/GameSystems.prefab", BuildGameSystems);

            var roomPrefabs = new Dictionary<string, GameObject>();
            foreach (RoomSpec spec in Rooms)
            {
                roomPrefabs[spec.Name] = EnsurePrefab(spec.PrefabPath, () => BuildRoom(spec, palette));
            }

            var allRooms = new List<GameObject>();
            foreach (RoomSpec spec in Rooms)
            {
                allRooms.Add(roomPrefabs[spec.Name]);
            }

            EnsureScene(MainScenePath, () => PopulateScene(allRooms, player, systems, palette, false));
            foreach ((string sceneName, string roomName) in Sandboxes)
            {
                var sandboxRooms = new List<GameObject> { roomPrefabs[roomName] };
                EnsureScene($"{SandboxFolder}/{sceneName}.unity", () => PopulateScene(sandboxRooms, player, systems, palette, true));
            }

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScenePath, true) };
            PlayerSettings.productName = "Working as Intended";
            PlayerSettings.companyName = "Game Jam 2 Team";
            AssetDatabase.SaveAssets();
            Debug.Log("[ScaffoldBuilder] Scaffold assets are in place.");
        }

        static void EnsureFolders()
        {
            EnsureFolder(SharedPrefabs);
            EnsureFolder(SharedMaterials);
            EnsureFolder(SandboxFolder);
            foreach (RoomSpec spec in Rooms)
            {
                EnsureFolder($"{RoomsFolder}/{spec.Name}");
            }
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

        static Palette EnsurePalette() => new Palette(
            EnsureMaterial("M_Floor", new Color(0.6f, 0.6f, 0.58f)),
            EnsureMaterial("M_Wall", new Color(0.78f, 0.78f, 0.75f)),
            EnsureMaterial("M_Trim", new Color(0.43f, 0.43f, 0.42f)),
            EnsureMaterial("M_Accent", new Color(0.12f, 0.48f, 0.55f)));

        static Material EnsureMaterial(string materialName, Color color)
        {
            string path = $"{SharedMaterials}/{materialName}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                return existing;
            }

            RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
            if (pipeline == null || pipeline.defaultMaterial == null)
            {
                throw new InvalidOperationException("No active render pipeline material. Is URP set in Graphics and Quality settings?");
            }

            var material = new Material(pipeline.defaultMaterial.shader) { name = materialName };
            material.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static GameObject EnsurePrefab(string path, Func<GameObject> build)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }

            GameObject instance = build();
            try
            {
                PrefabUtility.SaveAsPrefabAsset(instance, path, out bool saved);
                if (!saved)
                {
                    throw new InvalidOperationException($"Could not save prefab {path}.");
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }

            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        static void EnsureScene(string path, Action populate)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
            {
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            populate();
            if (!EditorSceneManager.SaveScene(scene, path))
            {
                throw new InvalidOperationException($"Could not save scene {path}.");
            }
        }

        static GameObject BuildPlayer()
        {
            var root = new GameObject("Player") { tag = "Player" };
            CharacterController body = root.AddComponent<CharacterController>();
            body.center = new Vector3(0f, 0.9f, 0f);
            body.height = 1.8f;
            body.radius = 0.35f;
            body.stepOffset = 0.3f;
            body.skinWidth = 0.05f;

            var cameraObject = new GameObject("PlayerCamera") { tag = "MainCamera" };
            cameraObject.transform.SetParent(root.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            Camera view = cameraObject.AddComponent<Camera>();
            view.nearClipPlane = 0.05f;
            view.fieldOfView = 70f;
            cameraObject.AddComponent<AudioListener>();
            view.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            root.AddComponent<PlayerMotor>().ConfigureCamera(view);
            root.AddComponent<PlayerIntegrity>();
            root.AddComponent<PlayerInteractor>();
            return root;
        }

        static GameObject BuildGameSystems()
        {
            var root = new GameObject("GameSystems");
            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystem.transform.SetParent(root.transform, false);
            root.AddComponent<SettingsMenu>();
            return root;
        }

        static GameObject BuildRoom(RoomSpec spec, Palette palette)
        {
            var root = new GameObject(spec.Name);
            BoxCollider bounds = root.AddComponent<BoxCollider>();
            bounds.isTrigger = true;
            bounds.center = new Vector3(0f, RoomHeight / 2f, RoomLength / 2f);
            bounds.size = new Vector3(RoomWidth - 0.1f, RoomHeight, RoomLength);
            RoomController room = root.AddComponent<RoomController>();

            BuildShell(Child(root.transform, "Geometry"), palette);

            Transform respawn = Child(root.transform, "RespawnPoint");
            respawn.localPosition = new Vector3(0f, 0.05f, 1.5f);

            LightKnob lightKnob = BuildLights(root.transform);
            PlayerJumpKnob jumpKnob = Child(root.transform, "JumpKnob").gameObject.AddComponent<PlayerJumpKnob>();
            jumpKnob.ConfigureFeedbackPoint(null, "Player jump height, 0.8 m to 2.4 m.");
            TransformKnob bridgeKnob = BuildDrawbridge(root.transform, palette);
            BuildPedestal(root.transform, palette);

            var kill = Child(root.transform, "PitKillVolume").gameObject.AddComponent<BoxCollider>();
            kill.transform.localPosition = new Vector3(0f, -5f, RoomLength / 2f);
            kill.size = new Vector3(RoomWidth, 2f, RoomLength);
            kill.isTrigger = true;
            kill.gameObject.AddComponent<KillVolume>();

            // Placeholder settings so every room is playable from the first pull. Owners replace them.
            room.Configure(spec.Version, spec.RoomName, spec.Accent, spec.CreatePatchNote(), spec.Breaks, respawn, new[]
            {
                SettingBinding.Slider("Brightness", lightKnob, 0.15f, honest: true),
                SettingBinding.Slider("Jump Height", jumpKnob, 0.25f, honest: true),
                SettingBinding.Toggle("Subtitles", bridgeKnob, false),
            });
            return root;
        }

        static void BuildShell(Transform geometry, Palette palette)
        {
            float halfWidth = RoomWidth / 2f;
            float sideWidth = (RoomWidth - DoorWidth) / 2f;
            Block(geometry, "Floor_Entry", new Vector3(0f, -0.1f, PitStart / 2f), new Vector3(RoomWidth, 0.2f, PitStart), palette.Floor, true);
            Block(geometry, "Floor_Exit", new Vector3(0f, -0.1f, (PitEnd + RoomLength) / 2f), new Vector3(RoomWidth, 0.2f, RoomLength - PitEnd), palette.Floor, true);
            Block(geometry, "Ceiling", new Vector3(0f, RoomHeight + 0.1f, RoomLength / 2f), new Vector3(RoomWidth, 0.2f, RoomLength), palette.Wall, true);
            Block(geometry, "Wall_Left", new Vector3(-(halfWidth + WallThickness / 2f), RoomHeight / 2f, RoomLength / 2f), new Vector3(WallThickness, RoomHeight, RoomLength), palette.Wall, true);
            Block(geometry, "Wall_Right", new Vector3(halfWidth + WallThickness / 2f, RoomHeight / 2f, RoomLength / 2f), new Vector3(WallThickness, RoomHeight, RoomLength), palette.Wall, true);
            Block(geometry, "EntryWall_Left", new Vector3(-(DoorWidth / 2f + sideWidth / 2f), RoomHeight / 2f, 0f), new Vector3(sideWidth, RoomHeight, WallThickness), palette.Wall, true);
            Block(geometry, "EntryWall_Right", new Vector3(DoorWidth / 2f + sideWidth / 2f, RoomHeight / 2f, 0f), new Vector3(sideWidth, RoomHeight, WallThickness), palette.Wall, true);
            Block(geometry, "EntryWall_Lintel", new Vector3(0f, (DoorHeight + RoomHeight) / 2f, 0f), new Vector3(DoorWidth, RoomHeight - DoorHeight, WallThickness), palette.Trim, true);
            Block(geometry, "Step", new Vector3(0f, StepHeight / 2f, StepCenterZ), new Vector3(RoomWidth, StepHeight, 1.5f), palette.Trim, true);
        }

        static LightKnob BuildLights(Transform room)
        {
            Transform group = Child(room, "Lights");
            var lights = new[]
            {
                CreatePointLight(group, "Light_A", new Vector3(0f, RoomHeight - 0.6f, 4.5f)),
                CreatePointLight(group, "Light_B", new Vector3(0f, RoomHeight - 0.6f, 13.5f)),
            };
            LightKnob knob = group.gameObject.AddComponent<LightKnob>();
            knob.Configure(lights, 0.2f, 8f);
            knob.ConfigureFeedbackPoint(lights[0].transform, "Intensity of the room's two ceiling lights.");
            return knob;
        }

        static Light CreatePointLight(Transform parent, string lightName, Vector3 position)
        {
            Transform lightTransform = Child(parent, lightName);
            lightTransform.localPosition = position;
            Light pointLight = lightTransform.gameObject.AddComponent<Light>();
            pointLight.type = LightType.Point;
            pointLight.range = 14f;
            pointLight.color = new Color(1f, 0.96f, 0.88f);
            pointLight.intensity = 2f;
            pointLight.shadows = LightShadows.None;
            return pointLight;
        }

        static TransformKnob BuildDrawbridge(Transform room, Palette palette)
        {
            Transform pivot = Child(room, "BridgePivot");
            pivot.localPosition = new Vector3(0f, 0f, PitStart);
            pivot.localRotation = Quaternion.Euler(-80f, 0f, 0f);
            float span = PitEnd - PitStart + 0.2f;
            GameObject deck = Block(pivot, "Bridge", new Vector3(0f, -0.1f, span / 2f), new Vector3(DoorWidth, 0.2f, span), palette.Accent, false);

            TransformKnob knob = pivot.gameObject.AddComponent<TransformKnob>();
            knob.Configure(pivot, pivot.localPosition, pivot.localPosition, new Vector3(-80f, 0f, 0f), Vector3.zero, 0.8f);
            knob.ConfigureFeedbackPoint(deck.transform, "Raises (0) or lowers (1) the drawbridge over the pit.");
            return knob;
        }

        static void BuildPedestal(Transform room, Palette palette)
        {
            GameObject pedestal = Block(room, "PatchNotePedestal", new Vector3(-4.5f, 0.55f, 2.5f), new Vector3(0.7f, 1.1f, 0.7f), palette.Trim, false);
            pedestal.AddComponent<PatchNotePickup>();
            Block(room, "PatchNoteCard", new Vector3(-4.5f, 1.13f, 2.5f), new Vector3(0.5f, 0.04f, 0.36f), palette.Accent, false);
        }

        static void PopulateScene(IReadOnlyList<GameObject> roomPrefabs, GameObject playerPrefab, GameObject systemsPrefab,
            Palette palette, bool settingsStartUnlocked)
        {
            AddLighting();

            var systems = (GameObject)PrefabUtility.InstantiatePrefab(systemsPrefab);
            SettingsMenu menu = systems.GetComponent<SettingsMenu>();
            menu.ConfigureStartUnlocked(settingsStartUnlocked);
            PrefabUtility.RecordPrefabInstancePropertyModifications(menu);

            Transform level = new GameObject("Level").transform;
            Block(level, "StartCap", new Vector3(0f, RoomHeight / 2f, -WallThickness), new Vector3(RoomWidth, RoomHeight, WallThickness), palette.Wall, true);
            float z = 0f;
            foreach (GameObject prefab in roomPrefabs)
            {
                var room = (GameObject)PrefabUtility.InstantiatePrefab(prefab, level);
                room.transform.localPosition = new Vector3(0f, 0f, z);
                z += RoomLength;
            }

            Block(level, "EndCap", new Vector3(0f, RoomHeight / 2f, z), new Vector3(RoomWidth + 2f * WallThickness, RoomHeight, WallThickness), palette.Wall, true);
            Transform exit = Child(level, "LevelExit");
            exit.localPosition = new Vector3(0f, RoomHeight / 2f, z - 1f);
            BoxCollider exitTrigger = exit.gameObject.AddComponent<BoxCollider>();
            exitTrigger.size = new Vector3(RoomWidth, RoomHeight, 1.5f);
            exitTrigger.isTrigger = true;
            exit.gameObject.AddComponent<LevelExit>();

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = new Vector3(0f, 0.05f, 1.5f);
        }

        static void AddLighting()
        {
            var sun = new GameObject("Directional Light");
            Light sunLight = sun.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.intensity = 1f;
            sunLight.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var volumeObject = new GameObject("Global Volume");
            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.22f, 0.22f, 0.24f);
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

        sealed class RoomSpec
        {
            readonly string[] changes;
            readonly string[] knownIssues;
            readonly bool unlocksSettings;

            public RoomSpec(string name, string version, string roomName, Color accent, string[] changes, string[] knownIssues,
                bool unlocksSettings, ConventionBreak breaks)
            {
                Name = name;
                Version = version;
                RoomName = roomName;
                Accent = accent;
                this.changes = changes;
                this.knownIssues = knownIssues;
                this.unlocksSettings = unlocksSettings;
                Breaks = breaks;
            }

            public string Name { get; }
            public string Version { get; }
            public string RoomName { get; }
            public Color Accent { get; }
            public ConventionBreak Breaks { get; }
            public string PrefabPath => $"{RoomsFolder}/{Name}/{Name}.prefab";

            public PatchNote CreatePatchNote() => new PatchNote(Version, RoomName, changes, knownIssues, unlocksSettings);
        }
    }
}
