using System;
using System.Collections.Generic;
using KnownIssues.Bots;
using KnownIssues.Bots.EditorTools;
using KnownIssues.Core;
using KnownIssues.EditorTools;
using KnownIssues.Feedback;
using KnownIssues.Feedback.EditorTools;
using KnownIssues.UI;
using KnownIssues.UI.EditorTools;
using KnownIssues.UI.Room4;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.AI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace KnownIssues.Integration.EditorTools
{
    /// <summary>
    /// Idempotent full-level integration builder across P1, P2, P3, and P4:
    /// wires cross-package audio/particle hooks, adds finale bots + baked NavMesh + decoy prompt to Room 5,
    /// dynamically chains all 5 rooms in Main.unity with zero overlap, and sets Build Settings.
    /// </summary>
    public static class LevelIntegrator
    {
        const string MainScenePath = "Assets/_Project/Scenes/Main.unity";
        const string Room1Path = "Assets/_Project/Rooms/Room_v1_0/Room_v1_0.prefab";
        const string Room4Path = "Assets/_Project/Rooms/Room_v1_3/Room_v1_3.prefab";
        const string Room5Path = "Assets/_Project/Rooms/Room_v2_0/Room_v2_0.prefab";
        const string Room5NavMeshPath = "Assets/_Project/Rooms/Room_v2_0/NavMesh_Room_v2_0.asset";
        const string BotPrefabPath = "Assets/_Project/Bots/Prefabs/Bot.prefab";
        const string FeedbackSystemsPath = "Assets/_Project/Feedback/Prefabs/FeedbackSystems.prefab";
        const string MixerPath = "Assets/_Project/Feedback/Audio/MainAudioMixer.mixer";
        const string ClipsFolder = "Assets/_Project/Feedback/Audio/Clips";
        const string TrimMatPath = "Assets/_Project/Shared/Materials/M_Trim.mat";
        const string AccentMatPath = "Assets/_Project/Shared/Materials/M_Accent.mat";

        const int NotWalkableArea = 1;
        const float RoomWidth = 14f;
        const float RoomHeight = 5f;
        const float WallThickness = 0.3f;

        static readonly string[] OrderedRoomNames =
        {
            "Room_v1_0",
            "Room_v1_1",
            "Room_v1_2",
            "Room_v1_3",
            "Room_v2_0",
        };

        [MenuItem("Working as Intended/Integrate Full Game")]
        public static void IntegrateAll()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Rebuild P1 (Room 1/5 base + Animator), P4 (Room 2), and P2 (Bot.prefab + Room 3)
            P1AssetBuilder.ApplyAll();
            P4AssetBuilder.BuildAll();
            Room3Builder.BuildAll();

            // 2. Wire Room 4 TrapDoor audio in place without disturbing P3 UI animation GUIDs
            WireRoom4TrapDoorAudio();

            // 3. Wire Room 1 KnobFeedback overrides in place
            WireRoom1KnobFeedback();

            // 4. Wire Room 5 KnobFeedback, PromptDecoy, baked NavMeshSurface, and Finale Bots in place
            IntegrateRoom5Finale();

            // 5. Dynamically chain all 5 rooms in Main.unity with exact lengths, clean EndCap, and FeedbackSystems
            AssembleMainScene();

            // 6. Register MainMenu (0) and Main (1) in Build Settings
            P3AssetBuilder.AddMainMenuToBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[LevelIntegrator] Full 5-room integration completed cleanly.");
        }

        static void WireRoom4TrapDoorAudio()
        {
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            AudioMixerGroup worldGroup = mixer != null && mixer.FindMatchingGroups("World").Length > 0
                ? mixer.FindMatchingGroups("World")[0]
                : null;
            AudioClip clunkClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{ClipsFolder}/SFX_Door_Close.wav");

            GameObject root = PrefabUtility.LoadPrefabContents(Room4Path);
            try
            {
                TrapDoor trap = root.GetComponentInChildren<TrapDoor>(true);
                if (trap != null)
                {
                    var so = new SerializedObject(trap);
                    so.FindProperty("mixerGroup").objectReferenceValue = worldGroup;
                    if (clunkClip != null)
                    {
                        so.FindProperty("clunkClip").objectReferenceValue = clunkClip;
                    }

                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                PrefabUtility.SaveAsPrefabAsset(root, Room4Path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void WireRoom1KnobFeedback()
        {
            AudioClip lightHum = LoadClip("SFX_KnobLight_Hum.wav");
            AudioClip jumpChirp = LoadClip("SFX_KnobJump_Chirp.wav");

            GameObject root = PrefabUtility.LoadPrefabContents(Room1Path);
            try
            {
                Transform lights = root.transform.Find("Lights");
                if (lights != null)
                {
                    SetKnobFeedback(lights.gameObject, lightHum, new Vector2(0.85f, 1.3f), 0.85f, 18, false);
                }

                Transform jump = root.transform.Find("JumpKnob");
                if (jump != null)
                {
                    SetKnobFeedback(jump.gameObject, jumpChirp, new Vector2(0.85f, 1.35f), 0.85f, 16, true);
                }

                PrefabUtility.SaveAsPrefabAsset(root, Room1Path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void IntegrateRoom5Finale()
        {
            AudioClip doorOpen = LoadClip("SFX_Door_Open.wav");
            AudioClip lightHum = LoadClip("SFX_KnobLight_Hum.wav");
            AudioClip fovWhoosh = LoadClip("SFX_KnobFov_Whoosh.wav");
            AudioClip jumpChirp = LoadClip("SFX_KnobJump_Chirp.wav");
            GameObject botPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefabPath)
                ?? throw new InvalidOperationException($"Missing Bot prefab at {BotPrefabPath}.");
            Material trimMat = AssetDatabase.LoadAssetAtPath<Material>(TrimMatPath);
            Material accentMat = AssetDatabase.LoadAssetAtPath<Material>(AccentMatPath);

            GameObject root = PrefabUtility.LoadPrefabContents(Room5Path);
            try
            {
                // Clean previous integration nodes so re-running is idempotent
                DestroyChildIfExists(root.transform, "StatusConsoleDecoy");
                DestroyChildIfExists(root.transform, "Routes");
                DestroyChildIfExists(root.transform, "Bots");

                // Attach KnobFeedback overrides
                SetKnobFeedbackIfFound(root.transform, "ResetExitDoorPivot", doorOpen, new Vector2(0.95f, 1.05f), 0.95f, 26, false);
                SetKnobFeedbackIfFound(root.transform, "DecoyBeacon", lightHum, new Vector2(0.85f, 1.25f), 0.85f, 18, false);
                SetKnobFeedbackIfFound(root.transform, "ArenaLights", lightHum, new Vector2(0.8f, 1.3f), 0.85f, 18, false);
                SetKnobFeedbackIfFound(root.transform, "DecoyFovKnob", fovWhoosh, new Vector2(0.85f, 1.25f), 0.8f, 14, true);
                SetKnobFeedbackIfFound(root.transform, "DecoyJumpKnob", jumpChirp, new Vector2(0.85f, 1.35f), 0.85f, 16, true);

                // Nearby decoy prop so WrongInteractPrompt visibly misplaces the pedestal's [E] prompt
                var decoyConsole = GameObject.CreatePrimitive(PrimitiveType.Cube);
                decoyConsole.name = "StatusConsoleDecoy";
                decoyConsole.transform.SetParent(root.transform, false);
                decoyConsole.transform.localPosition = new Vector3(-1.2f, 0.55f, 3.2f);
                decoyConsole.transform.localScale = new Vector3(0.65f, 1.1f, 0.55f);
                decoyConsole.GetComponent<MeshRenderer>().sharedMaterial = trimMat;
                var decoyScreen = GameObject.CreatePrimitive(PrimitiveType.Cube);
                decoyScreen.name = "Screen";
                decoyScreen.transform.SetParent(decoyConsole.transform, false);
                decoyScreen.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                decoyScreen.transform.localScale = new Vector3(0.75f, 0.08f, 0.65f);
                decoyScreen.GetComponent<MeshRenderer>().sharedMaterial = accentMat;
                Object.DestroyImmediate(decoyScreen.GetComponent<Collider>());
                decoyConsole.AddComponent<PromptDecoy>();

                // Configure NavMesh modifiers & bake NavMeshSurface on Geometry
                Transform geo = root.transform.Find("Geometry")
                    ?? throw new InvalidOperationException("Room_v2_0 has no Geometry child.");
                DestroyChildIfExists(geo, "NoWalk_EntrySafeZone");
                DestroyChildIfExists(geo, "NoWalk_CreditsCorridor");
                NavMeshSurface oldSurface = geo.GetComponent<NavMeshSurface>();
                if (oldSurface != null)
                {
                    Object.DestroyImmediate(oldSurface);
                }

                AddNoWalkVolume(geo, "NoWalk_EntrySafeZone", new Vector3(0f, 1.25f, 1.8f), new Vector3(RoomWidth, 3f, 3.6f));
                AddNoWalkVolume(geo, "NoWalk_CreditsCorridor", new Vector3(0f, 1.25f, 20.8f), new Vector3(RoomWidth, 3f, 10.4f));
                BakeRoom5NavMesh(geo);

                // Spawn 2 closing-in finale bots around the arena pillars
                Transform routesRoot = Child(root.transform, "Routes");
                Transform botsRoot = Child(root.transform, "Bots");

                SpawnFinaleBot(
                    "Bot_Finale_Left",
                    new Vector3(-4.8f, 0f, 13.0f),
                    new[]
                    {
                        new Vector3(-4.8f, 0f, 13.0f),
                        new Vector3(-4.8f, 0f, 5.2f),
                        new Vector3(-1.2f, 0f, 5.8f),
                        new Vector3(-1.2f, 0f, 12.8f),
                    },
                    routesRoot,
                    botsRoot,
                    botPrefab);

                SpawnFinaleBot(
                    "Bot_Finale_Right",
                    new Vector3(4.8f, 0f, 13.0f),
                    new[]
                    {
                        new Vector3(4.8f, 0f, 13.0f),
                        new Vector3(4.8f, 0f, 5.2f),
                        new Vector3(1.2f, 0f, 5.8f),
                        new Vector3(1.2f, 0f, 12.8f),
                    },
                    routesRoot,
                    botsRoot,
                    botPrefab);

                PrefabUtility.SaveAsPrefabAsset(root, Room5Path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void SpawnFinaleBot(string botName, Vector3 startPos, Vector3[] points, Transform routesRoot,
            Transform botsRoot, GameObject botPrefab)
        {
            Transform routeTransform = Child(routesRoot, $"{botName}_Route");
            var waypoints = new Transform[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                waypoints[i] = Child(routeTransform, $"WP_{i}");
                waypoints[i].localPosition = points[i];
            }

            BotRoute route = routeTransform.gameObject.AddComponent<BotRoute>();
            var routeSo = new SerializedObject(route);
            SerializedProperty wpArray = routeSo.FindProperty("waypoints");
            wpArray.arraySize = waypoints.Length;
            for (int i = 0; i < waypoints.Length; i++)
            {
                wpArray.GetArrayElementAtIndex(i).objectReferenceValue = waypoints[i];
            }

            routeSo.FindProperty("parkAtEnd").boolValue = false;
            routeSo.ApplyModifiedPropertiesWithoutUndo();

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(botPrefab, botsRoot);
            instance.name = botName;
            instance.transform.localPosition = startPos;
            Vector3 dir = points[1] - points[0];
            dir.y = 0f;
            instance.transform.localRotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

            BotController bot = instance.GetComponent<BotController>();
            Transform eye = instance.transform.Find("Rig/Eye");
            Transform trail = instance.transform.Find("TrailAnchor");
            AudioSource footsteps = instance.transform.Find("Footsteps")?.GetComponent<AudioSource>();
            Animator anim = instance.GetComponent<Animator>();

            var botSo = new SerializedObject(bot);
            SerializedProperty routesProp = botSo.FindProperty("routes");
            routesProp.arraySize = 1;
            routesProp.GetArrayElementAtIndex(0).objectReferenceValue = route;
            botSo.FindProperty("eye").objectReferenceValue = eye;
            botSo.FindProperty("trailAnchor").objectReferenceValue = trail;
            botSo.FindProperty("footsteps").objectReferenceValue = footsteps;
            botSo.FindProperty("animator").objectReferenceValue = anim;
            botSo.FindProperty("baseSpeed").floatValue = 2.2f;
            botSo.FindProperty("chaseSpeedMultiplier").floatValue = 1.25f;
            botSo.FindProperty("sightRange").floatValue = 10f;
            botSo.FindProperty("contactDamage").floatValue = 35f;
            botSo.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.RecordPrefabInstancePropertyModifications(bot);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
        }

        static void BakeRoom5NavMesh(Transform geometry)
        {
            const float length = 26f;
            NavMeshSurface surface = geometry.gameObject.AddComponent<NavMeshSurface>();
            surface.agentTypeID = 0;
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;
            surface.layerMask = ~0;
            surface.defaultArea = 0;
            surface.ignoreNavMeshAgent = true;
            surface.ignoreNavMeshObstacle = true;

            var markups = new List<NavMeshBuildMarkup>();
            var sources = new List<NavMeshBuildSource>();
            NavMeshEditorHelpers.CollectSourcesInStage(geometry, ~0, NavMeshCollectGeometry.RenderMeshes, 0, false,
                markups, false, geometry.gameObject.scene, sources);

            foreach (NavMeshModifierVolume volume in geometry.GetComponentsInChildren<NavMeshModifierVolume>())
            {
                Vector3 scale = volume.transform.lossyScale;
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.ModifierBox,
                    transform = Matrix4x4.TRS(volume.transform.TransformPoint(volume.center), volume.transform.rotation, Vector3.one),
                    size = Vector3.Scale(volume.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))),
                    area = volume.area,
                });
            }

            var bounds = new Bounds(new Vector3(0f, RoomHeight / 2f, length / 2f), new Vector3(RoomWidth + 2f, RoomHeight + 3f, length + 2f));
            NavMeshData baked = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(surface.GetBuildSettings(), sources, bounds,
                geometry.position, geometry.rotation);
            if (baked == null)
            {
                throw new InvalidOperationException("Room 5 NavMesh bake returned null.");
            }

            baked.name = "NavMesh_Room_v2_0";
            var existing = AssetDatabase.LoadAssetAtPath<NavMeshData>(Room5NavMeshPath);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(baked, Room5NavMeshPath);
                surface.navMeshData = baked;
            }
            else
            {
                EditorUtility.CopySerialized(baked, existing);
                existing.name = baked.name;
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssetIfDirty(existing);
                Object.DestroyImmediate(baked);
                surface.navMeshData = existing;
            }
        }

        static void AssembleMainScene()
        {
            Scene scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            GameObject level = GameObject.Find("Level")
                ?? throw new InvalidOperationException("Main.unity has no Level root.");

            float currentZ = 0f;
            foreach (string roomName in OrderedRoomNames)
            {
                Transform roomTransform = level.transform.Find(roomName)
                    ?? throw new InvalidOperationException($"Main.unity is missing {roomName} under Level.");
                RoomController room = roomTransform.GetComponent<RoomController>()
                    ?? throw new InvalidOperationException($"{roomName} has no RoomController.");

                roomTransform.localPosition = new Vector3(0f, 0f, currentZ);
                roomTransform.localRotation = Quaternion.identity;
                currentZ += room.RoomLength;
            }

            Transform startCap = level.transform.Find("StartCap");
            if (startCap != null)
            {
                startCap.localPosition = new Vector3(0f, RoomHeight / 2f, -WallThickness);
            }

            Transform endCap = level.transform.Find("EndCap");
            if (endCap != null)
            {
                endCap.localPosition = new Vector3(0f, RoomHeight / 2f, currentZ);
                endCap.localScale = new Vector3(RoomWidth + 2f * WallThickness, RoomHeight, WallThickness);
            }

            // Room 5 owns the RealExitTerminal and CorridorLevelExit; remove the legacy scene-level LevelExit.
            Transform legacyExit = level.transform.Find("LevelExit");
            if (legacyExit != null)
            {
                Object.DestroyImmediate(legacyExit.gameObject);
            }

            // Ensure FeedbackSystems is present
            if (Object.FindAnyObjectByType<FeedbackRouter>() == null)
            {
                GameObject feedbackPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FeedbackSystemsPath);
                if (feedbackPrefab != null)
                {
                    PrefabUtility.InstantiatePrefab(feedbackPrefab, scene);
                }
            }

            // Ensure SettingsMenu starts locked in Main.unity (unlocked by Room 1's patch note)
            SettingsMenu settingsMenu = Object.FindAnyObjectByType<SettingsMenu>();
            if (settingsMenu != null)
            {
                var menuSo = new SerializedObject(settingsMenu);
                menuSo.FindProperty("startUnlocked").boolValue = false;
                menuSo.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static void AddNoWalkVolume(Transform parent, string name, Vector3 center, Vector3 size)
        {
            Transform t = Child(parent, name);
            t.localPosition = center;
            NavMeshModifierVolume vol = t.gameObject.AddComponent<NavMeshModifierVolume>();
            vol.center = Vector3.zero;
            vol.size = size;
            vol.area = NotWalkableArea;
        }

        static void SetKnobFeedbackIfFound(Transform root, string childName, AudioClip clip, Vector2 pitch,
            float volume, int burstCount, bool force2D)
        {
            Transform child = root.Find(childName);
            if (child != null)
            {
                SetKnobFeedback(child.gameObject, clip, pitch, volume, burstCount, force2D);
            }
        }

        static void SetKnobFeedback(GameObject target, AudioClip clip, Vector2 pitch, float volume, int burstCount, bool force2D)
        {
            KnobFeedback fb = target.GetComponent<KnobFeedback>();
            if (fb == null)
            {
                fb = target.AddComponent<KnobFeedback>();
            }

            var so = new SerializedObject(fb);
            so.FindProperty("clip").objectReferenceValue = clip;
            so.FindProperty("pitchRange").vector2Value = pitch;
            so.FindProperty("volume").floatValue = volume;
            so.FindProperty("burstCount").intValue = burstCount;
            so.FindProperty("force2D").boolValue = force2D;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static AudioClip LoadClip(string fileName)
        {
            string path = $"{ClipsFolder}/{fileName}";
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path)
                ?? throw new InvalidOperationException($"Expected audio clip missing at {path}.");
        }

        static void DestroyChildIfExists(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }
        }

        static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }
    }
}
