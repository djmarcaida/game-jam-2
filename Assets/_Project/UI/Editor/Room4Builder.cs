using System.Collections.Generic;
using KnownIssues.Core;
using KnownIssues.UI.Room4;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace KnownIssues.UI.EditorTools
{
    /// <summary>
    /// Builds Room 4, v1.3 Stability Patch, inside the existing placeholder prefab (keeping its
    /// RoomController, patch note, convention breaks, respawn point, pedestal and knobs).
    ///
    /// Layout along +Z (local metres), 14 m wide, open far end:
    ///   0-4    entry hall: patch-note pedestal, bug-report kiosk (wrong prompt decoy)
    ///   4-20   corridor, fake PAUSE at z 11 wakes a sentry behind the player
    ///   20-25  safe zone (the sentry's route ends at z 19)
    ///   25-30  trap door over a 4 m shaft, fake GAME OVER while falling; upper corridor is a dead end
    ///   25-38  lower corridor (y = -4), then a ramp back up to y = 0 at z 46
    ///   46-62  wide hall, fake LOADING at z 47, two sentries cross the path; exit hum at z 61.5
    /// </summary>
    static class Room4Builder
    {
        const string PrefabPath = "Assets/_Project/Rooms/Room_v1_3/Room_v1_3.prefab";
        const string SandboxPath = "Assets/_Project/Scenes/Sandbox/Sandbox_P3_UI.unity";
        const string MaterialsFolder = "Assets/_Project/Rooms/Room_v1_3/Materials";
        const string SharedMaterials = "Assets/_Project/Shared/Materials";
        const string FeedbackSystemsPath = "Assets/_Project/Feedback/Prefabs/FeedbackSystems.prefab";
        const string MixerPath = "Assets/_Project/Feedback/Audio/MainAudioMixer.mixer";
        const string ClipsFolder = "Assets/_Project/Feedback/Audio/Clips";
        public const float Length = 62f;

        static readonly HashSet<string> Keep = new HashSet<string>
        {
            "RespawnPoint", "Lights", "JumpKnob", "PatchNotePedestal", "PatchNoteCard", "PitKillVolume"
        };

        static Material floor, wall, trim, accent, sentryBody, sentryEye, safeZone, exitGlow;
        static AudioMixerGroup worldGroup;
        static AudioClip footstepLoop, exitBeacon, trapDoorClunk;

        public static void Build()
        {
            LoadMaterials();
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                {
                    Transform child = root.transform.GetChild(i);
                    if (!Keep.Contains(child.name))
                    {
                        Object.DestroyImmediate(child.gameObject);
                    }
                }

                RoomController room = root.GetComponent<RoomController>();
                BoxCollider bounds = root.GetComponent<BoxCollider>();
                bounds.isTrigger = true;
                bounds.center = new Vector3(0f, 0.5f, Length / 2f);
                bounds.size = new Vector3(13.9f, 9f, Length);

                Transform kill = root.transform.Find("PitKillVolume");
                kill.localPosition = new Vector3(0f, -9f, Length / 2f);
                BoxCollider killBox = kill.GetComponent<BoxCollider>();
                killBox.center = Vector3.zero;
                killBox.size = new Vector3(16f, 2f, Length + 4f);

                BuildGeometry(Child(root.transform, "Geometry"));
                LightKnob lightKnob = BuildLights(root.transform.Find("Lights"));
                PlayerFovKnob fovKnob = Child(root.transform, "FovKnob").gameObject.AddComponent<PlayerFovKnob>();
                BuildEntryProps(root.transform);
                BuildBeats(root.transform);
                ConfigureSettings(room, lightKnob, root.transform.Find("JumpKnob").GetComponent<SettingKnob>(), fovKnob);

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>The scaffold capped the sandbox at 18 m; move the cap and exit to the end of the longer room.</summary>
        public static void FixSandboxScene()
        {
            Scene scene = EditorSceneManager.OpenScene(SandboxPath, OpenSceneMode.Single);
            foreach (GameObject top in scene.GetRootGameObjects())
            {
                if (top.name != "Level")
                {
                    continue;
                }

                Transform cap = top.transform.Find("EndCap");
                if (cap != null)
                {
                    Vector3 p = cap.localPosition;
                    cap.localPosition = new Vector3(p.x, p.y, Length);
                }

                Transform exit = top.transform.Find("LevelExit");
                if (exit != null)
                {
                    Vector3 p = exit.localPosition;
                    exit.localPosition = new Vector3(p.x, p.y, Length - 1f);
                }
            }

            // P4's FeedbackSystems: sparks, mixer snapshot and the real-pause chime.
            var feedback = AssetDatabase.LoadAssetAtPath<GameObject>(FeedbackSystemsPath);
            bool hasFeedback = false;
            foreach (GameObject top in scene.GetRootGameObjects())
            {
                hasFeedback |= PrefabUtility.GetCorrespondingObjectFromSource(top) == feedback;
            }

            if (feedback != null && !hasFeedback)
            {
                PrefabUtility.InstantiatePrefab(feedback, scene);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ---------- Geometry ----------

        static void BuildGeometry(Transform g)
        {
            const float doorWidth = 3f, doorHeight = 3.5f, height = 5f, half = 7f, t = 0.3f;
            float side = (14f - doorWidth) / 2f;

            // Entry wall with doorway, outer shell, ceiling.
            Block(g, "EntryWall_Left", new Vector3(-(doorWidth / 2f + side / 2f), height / 2f, 0f), new Vector3(side, height, t), wall);
            Block(g, "EntryWall_Right", new Vector3(doorWidth / 2f + side / 2f, height / 2f, 0f), new Vector3(side, height, t), wall);
            Block(g, "EntryWall_Lintel", new Vector3(0f, (doorHeight + height) / 2f, 0f), new Vector3(doorWidth, height - doorHeight, t), trim);
            Block(g, "Wall_Left", new Vector3(-(half + t / 2f), height / 2f, Length / 2f), new Vector3(t, height, Length), wall);
            Block(g, "Wall_Right", new Vector3(half + t / 2f, height / 2f, Length / 2f), new Vector3(t, height, Length), wall);
            Block(g, "Ceiling", new Vector3(0f, height + 0.1f, Length / 2f), new Vector3(14f, 0.2f, Length), wall);

            // Upper floors: entry + corridor, the slab over the lower corridor, the last hall.
            Block(g, "Floor_Entry", new Vector3(0f, -0.1f, 12.5f), new Vector3(14f, 0.2f, 25f), floor);
            Block(g, "Floor_Slab", new Vector3(0f, -0.1f, 34f), new Vector3(14f, 0.2f, 8f), floor);
            Block(g, "Floor_Hall", new Vector3(0f, -0.1f, 54f), new Vector3(14f, 0.2f, 16f), floor);

            // Corridor 1 (x -2..2) from z 4 to the dead end at z 30.
            Block(g, "Corridor_Front_L", new Vector3(-4.575f, height / 2f, 4f), new Vector3(5.15f, height, t), wall);
            Block(g, "Corridor_Front_R", new Vector3(4.575f, height / 2f, 4f), new Vector3(5.15f, height, t), wall);
            Block(g, "Corridor_Wall_L", new Vector3(-2.15f, height / 2f, 17f), new Vector3(t, height, 26f), wall);
            Block(g, "Corridor_Wall_R", new Vector3(2.15f, height / 2f, 17f), new Vector3(t, height, 26f), wall);
            Block(g, "DeadEnd_Wall", new Vector3(0f, height / 2f, 30f), new Vector3(14f, height, t), wall);
            Block(g, "SafeZone_Floor", new Vector3(0f, 0.01f, 22.5f), new Vector3(4f, 0.02f, 5f), safeZone, collide: false);

            // Shaft and lower corridor (y -4), then the ramp up.
            Block(g, "Lower_Floor", new Vector3(0f, -4.1f, 31.5f), new Vector3(4f, 0.2f, 13f), floor);
            Block(g, "Lower_Back", new Vector3(0f, -2f, 24.85f), new Vector3(4.3f, 4f, t), wall);
            Block(g, "Lower_Wall_L", new Vector3(-2.15f, -2f, 31.5f), new Vector3(t, 4f, 13f), wall);
            Block(g, "Lower_Wall_R", new Vector3(2.15f, -2f, 31.5f), new Vector3(t, 4f, 13f), wall);
            float angle = Mathf.Atan2(4f, 8f) * Mathf.Rad2Deg;
            GameObject ramp = Block(g, "Ramp", new Vector3(0f, -2.089f, 42.045f), new Vector3(4f, 0.2f, Mathf.Sqrt(80f)), trim);
            ramp.transform.localRotation = Quaternion.Euler(-angle, 0f, 0f);
            Block(g, "Ramp_Wall_L", new Vector3(-2.15f, 0.5f, 42f), new Vector3(t, 9f, 8f), wall);
            Block(g, "Ramp_Wall_R", new Vector3(2.15f, 0.5f, 42f), new Vector3(t, 9f, 8f), wall);

            // Last hall (x -4..4).
            Block(g, "Hall_Front_L", new Vector3(-4.575f, height / 2f, 46f), new Vector3(5.15f, height, t), wall);
            Block(g, "Hall_Front_R", new Vector3(4.575f, height / 2f, 46f), new Vector3(5.15f, height, t), wall);
            Block(g, "Hall_Wall_L", new Vector3(-4.15f, height / 2f, 54f), new Vector3(t, height, 16f), wall);
            Block(g, "Hall_Wall_R", new Vector3(4.15f, height / 2f, 54f), new Vector3(t, height, 16f), wall);

            Sign(g, "Sign_SafeZone", "SAFE ZONE", new Vector3(0f, 3.6f, 24.8f), Quaternion.identity, new Color(0.4f, 1f, 0.5f));
            Sign(g, "Sign_Exit", "EXIT", new Vector3(0f, 3.9f, Length - 0.2f), Quaternion.identity, new Color(0.4f, 0.95f, 1f));
            Block(g, "ExitFrame_Top", new Vector3(0f, 3.4f, Length - 0.3f), new Vector3(3.2f, 0.15f, 0.15f), exitGlow, collide: false);
        }

        static LightKnob BuildLights(Transform group)
        {
            for (int i = group.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(group.GetChild(i).gameObject);
            }

            var specs = new (string name, Vector3 pos, float range)[]
            {
                ("Light_Entry", new Vector3(0f, 4.4f, 2f), 10f),
                ("Light_Corridor_A", new Vector3(0f, 4.4f, 9f), 9f),
                ("Light_Corridor_B", new Vector3(0f, 4.4f, 16f), 9f),
                ("Light_Lower", new Vector3(0f, -1f, 31f), 9f),
                ("Light_Ramp", new Vector3(0f, 3f, 42f), 10f),
                ("Light_Hall_A", new Vector3(0f, 4.4f, 50f), 10f),
                ("Light_Hall_B", new Vector3(0f, 4.4f, 58f), 10f),
            };

            var lights = new List<Light>();
            foreach (var spec in specs)
            {
                lights.Add(PointLight(group, spec.name, spec.pos, spec.range, new Color(1f, 0.96f, 0.88f), 2f));
            }

            PointLight(group.parent, "SafeZoneGlow", new Vector3(0f, 2.5f, 22.5f), 6f, new Color(0.4f, 1f, 0.5f), 2.5f);

            LightKnob knob = group.GetComponent<LightKnob>();
            var so = new SerializedObject(knob);
            SerializedProperty array = so.FindProperty("lights");
            array.arraySize = lights.Count;
            for (int i = 0; i < lights.Count; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = lights[i];
            }

            so.FindProperty("feedbackPoint").objectReferenceValue = lights[0].transform;
            so.ApplyModifiedPropertiesWithoutUndo();
            return knob;
        }

        static void BuildEntryProps(Transform room)
        {
            Transform pedestal = room.Find("PatchNotePedestal");
            pedestal.gameObject.AddComponent<PromptDecoy>();

            Transform kiosk = Child(room, "BugReportKiosk");
            kiosk.localPosition = new Vector3(4.5f, 0f, 2.5f);
            kiosk.localRotation = Quaternion.Euler(0f, 90f, 0f); // screen (local -Z) faces the room centre
            GameObject body = Block(kiosk, "Body", new Vector3(0f, 0.7f, 0f), new Vector3(0.9f, 1.4f, 0.5f), trim, isStatic: false);
            Block(kiosk, "Screen", new Vector3(0f, 1.05f, -0.26f), new Vector3(0.7f, 0.45f, 0.04f), exitGlow, collide: false, isStatic: false);
            Transform anchor = Child(kiosk, "PromptAnchor");
            anchor.localPosition = new Vector3(0f, 1.5f, 0f);
            body.AddComponent<BugReportKiosk>().Configure(anchor);
            Sign(kiosk, "Label", "REPORT A BUG", new Vector3(0f, 1.75f, -0.26f), Quaternion.identity, Color.white, 0.25f);
        }

        // ---------- The three beats ----------

        static void BuildBeats(Transform room)
        {
            Transform beats = Child(room, "Beats");

            // Beat 1: fake pause. A dormant sentry behind the player wakes when PAUSED appears.
            CorridorSentry chaser = Sentry(beats, "Sentry_Chaser", new Vector3(1.4f, 0f, 5.2f),
                new[] { new Vector3(1.4f, 0f, 5.2f), new Vector3(0f, 0f, 8.5f), new Vector3(0f, 0f, 19f) },
                speed: 3.4f, loop: false, awake: false, damage: 34f);
            FakeScreenTrigger pause = Trigger<FakeScreenTrigger>(beats, "Trigger_FakePause", new Vector3(0f, 1.5f, 11f), new Vector3(4f, 3f, 0.6f));
            pause.Configure(FakeScreenType.Pause, true, true);
            UnityEventTools.AddPersistentListener(pause.OnTriggered, chaser.WakeUp);
            Trigger<ToastTrigger>(beats, "Toast_SafeZone", new Vector3(0f, 1.5f, 21f), new Vector3(4f, 3f, 0.6f))
                .Configure("Pause ended. Thank you for your patience.", true);

            // Beat 2: the floor drops, GAME OVER shows mid-fall, the landing is safe.
            Transform hinge = Child(beats, "TrapHinge");
            hinge.localPosition = new Vector3(0f, 0f, 25f);
            Block(hinge, "TrapPanel", new Vector3(0f, -0.1f, 2.5f), new Vector3(4f, 0.2f, 5f), floor, isStatic: false);
            Trigger<TrapDoor>(beats, "Trigger_TrapDoor", new Vector3(0f, 1f, 27.6f), new Vector3(4f, 2f, 4.6f))
                .Configure(hinge, worldGroup, trapDoorClunk);
            Trigger<FakeScreenTrigger>(beats, "Trigger_FakeGameOver", new Vector3(0f, -1.2f, 27.5f), new Vector3(4f, 0.8f, 5f))
                .Configure(FakeScreenType.GameOver, true, true);
            Trigger<ToastTrigger>(beats, "Toast_Landed", new Vector3(0f, -3f, 33f), new Vector3(4f, 3f, 0.6f))
                .Configure("Game Over cancelled. Progress saved anyway.", true);

            // Beat 3: fake loading over a hall with two crossing sentries. Listen, then go.
            Trigger<FakeScreenTrigger>(beats, "Trigger_FakeLoading", new Vector3(0f, 1.5f, 47.2f), new Vector3(4f, 3f, 0.6f))
                .Configure(FakeScreenType.Loading, true, true);
            Sentry(beats, "Sentry_Crossing_A", new Vector3(-3.2f, 0f, 52f),
                new[] { new Vector3(-3.2f, 0f, 52f), new Vector3(3.2f, 0f, 52f) }, speed: 2.6f, loop: true, awake: true, damage: 30f);
            Sentry(beats, "Sentry_Crossing_B", new Vector3(3.2f, 0f, 57.5f),
                new[] { new Vector3(3.2f, 0f, 57.5f), new Vector3(-3.2f, 0f, 57.5f) }, speed: 3.2f, loop: true, awake: true, damage: 30f);

            Transform hum = Child(beats, "ExitHum");
            hum.localPosition = new Vector3(0f, 1.5f, Length - 0.5f);
            AudioSource humSource = hum.gameObject.AddComponent<AudioSource>();
            humSource.clip = exitBeacon; // P4's beacon; HumSource falls back to a generated hum when missing
            humSource.outputAudioMixerGroup = worldGroup;
            hum.gameObject.AddComponent<HumSource>();
            Trigger<ToastTrigger>(beats, "Toast_Exit", new Vector3(0f, 1.5f, Length - 1.2f), new Vector3(8f, 3f, 0.6f))
                .Configure("Stability Patch installed successfully.", true);
        }

        static CorridorSentry Sentry(Transform parent, string name, Vector3 home, Vector3[] route, float speed, bool loop, bool awake, float damage)
        {
            Transform root = Child(parent, name);
            root.localPosition = home;
            Vector3 firstLeg = route.Length > 1 ? route[1] - route[0] : Vector3.forward;
            root.localRotation = Quaternion.LookRotation(firstLeg.sqrMagnitude > 0f ? firstLeg.normalized : Vector3.forward);

            CapsuleCollider body = root.gameObject.AddComponent<CapsuleCollider>();
            body.center = new Vector3(0f, 0.9f, 0f);
            body.height = 1.8f;
            body.radius = 0.4f;

            GameObject capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            capsule.name = "Body";
            capsule.transform.SetParent(root, false);
            capsule.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            capsule.transform.localScale = new Vector3(0.8f, 0.9f, 0.8f);
            capsule.GetComponent<MeshRenderer>().sharedMaterial = sentryBody;
            Object.DestroyImmediate(capsule.GetComponent<Collider>());

            Block(root, "Visor", new Vector3(0f, 1.45f, 0.33f), new Vector3(0.55f, 0.14f, 0.12f), sentryEye, collide: false, isStatic: false);
            Light eye = PointLight(root, "EyeLight", new Vector3(0f, 1.45f, 0.6f), 4.5f, new Color(1f, 0.15f, 0.1f), 3f);

            Transform routeRoot = Child(parent, name + "_Route");
            var points = new Transform[route.Length];
            for (int i = 0; i < route.Length; i++)
            {
                points[i] = Child(routeRoot, $"WP_{i}");
                points[i].localPosition = route[i];
            }

            root.gameObject.AddComponent<AudioSource>().outputAudioMixerGroup = worldGroup;
            CorridorSentry sentry = root.gameObject.AddComponent<CorridorSentry>();
            sentry.Configure(points, speed, loop, awake, damage, eye);
            sentry.ConfigureFootsteps(footstepLoop, true);
            return sentry;
        }

        static T Trigger<T>(Transform parent, string name, Vector3 center, Vector3 size) where T : Component
        {
            Transform t = Child(parent, name);
            t.localPosition = center;
            BoxCollider box = t.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            return t.gameObject.AddComponent<T>();
        }

        // ---------- Settings ----------

        static void ConfigureSettings(RoomController room, SettingKnob lights, SettingKnob jump, SettingKnob fov)
        {
            var so = new SerializedObject(room);
            SerializedProperty settings = so.FindProperty("settings");
            settings.arraySize = 3;
            Slider(settings.GetArrayElementAtIndex(0), "Brightness", lights, 0.4f);
            Slider(settings.GetArrayElementAtIndex(1), "Jump Height", jump, 0.25f);
            Slider(settings.GetArrayElementAtIndex(2), "Field of View", fov, 0.33f);
            // P1's room toast hook: raised through GameEvents.ToastRequested on the first setting change.
            SerializedProperty toast = so.FindProperty("firstSettingToast");
            if (toast != null)
            {
                toast.stringValue = "Stability improved. Everything is working as intended.";
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Slider(SerializedProperty row, string label, SettingKnob target, float defaultValue)
        {
            row.FindPropertyRelative("label").stringValue = label;
            row.FindPropertyRelative("control").enumValueIndex = (int)SettingControl.Slider;
            row.FindPropertyRelative("invertValue").boolValue = false;
            row.FindPropertyRelative("options").arraySize = 0;
            row.FindPropertyRelative("optionValues").arraySize = 0;
            row.FindPropertyRelative("defaultRaw").floatValue = defaultValue;
            row.FindPropertyRelative("target").objectReferenceValue = target;
            row.FindPropertyRelative("honest").boolValue = true;
        }

        // ---------- Helpers ----------

        static void LoadMaterials()
        {
            floor = AssetDatabase.LoadAssetAtPath<Material>($"{SharedMaterials}/M_Floor.mat");
            wall = AssetDatabase.LoadAssetAtPath<Material>($"{SharedMaterials}/M_Wall.mat");
            trim = AssetDatabase.LoadAssetAtPath<Material>($"{SharedMaterials}/M_Trim.mat");
            accent = AssetDatabase.LoadAssetAtPath<Material>($"{SharedMaterials}/M_Accent.mat");
            P3AssetBuilder.EnsureFolder(MaterialsFolder);
            sentryBody = EnsureMaterial("M_Sentry", new Color(0.22f, 0.2f, 0.22f), Color.black);
            sentryEye = EnsureMaterial("M_SentryEye", new Color(1f, 0.2f, 0.15f), new Color(3f, 0.3f, 0.2f));
            safeZone = EnsureMaterial("M_SafeZone", new Color(0.3f, 0.8f, 0.4f), new Color(0.3f, 1.2f, 0.45f));
            exitGlow = EnsureMaterial("M_ExitGlow", new Color(0.4f, 0.9f, 1f), new Color(0.6f, 1.8f, 2.2f));

            // P4's audio. Any of these may be missing; the runtime then uses generated sounds.
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            AudioMixerGroup[] world = mixer != null ? mixer.FindMatchingGroups("World") : new AudioMixerGroup[0];
            worldGroup = world.Length > 0 ? world[0] : null;
            footstepLoop = AssetDatabase.LoadAssetAtPath<AudioClip>($"{ClipsFolder}/Loop_Bot_Footsteps.wav");
            exitBeacon = AssetDatabase.LoadAssetAtPath<AudioClip>($"{ClipsFolder}/Loop_Exit_Beacon.wav");
            trapDoorClunk = AssetDatabase.LoadAssetAtPath<AudioClip>($"{ClipsFolder}/SFX_Door_Close.wav");
        }

        static Material EnsureMaterial(string name, Color baseColor, Color emission)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                return existing;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", baseColor);
            if (emission.maxColorComponent > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static GameObject Block(Transform parent, string name, Vector3 center, Vector3 size, Material material,
            bool collide = true, bool isStatic = true)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent, false);
            block.transform.localPosition = center;
            block.transform.localScale = size;
            block.GetComponent<MeshRenderer>().sharedMaterial = material != null ? material : accent;
            block.isStatic = isStatic;
            if (!collide)
            {
                Object.DestroyImmediate(block.GetComponent<Collider>());
            }

            return block;
        }

        static Light PointLight(Transform parent, string name, Vector3 position, float range, Color color, float intensity)
        {
            Transform t = Child(parent, name);
            t.localPosition = position;
            Light light = t.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = range;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }

        static void Sign(Transform parent, string name, string text, Vector3 position, Quaternion rotation, Color color, float size = 0.6f)
        {
            Transform t = Child(parent, name);
            t.localPosition = position;
            // TextMeshPro faces -Z; rotate so the text reads toward the approaching player (who looks along +Z).
            t.localRotation = rotation;
            TextMeshPro label = t.gameObject.AddComponent<TextMeshPro>();
            label.text = text;
            label.fontSize = size * 10f;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.sizeDelta = new Vector2(6f, 1.5f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
        }
    }
}
