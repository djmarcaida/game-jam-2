using System;
using System.Collections.Generic;
using KnownIssues.Core;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using L = KnownIssues.Bots.EditorTools.Room3Layout;

namespace KnownIssues.Bots.EditorTools
{
    /// <summary>
    /// Rebuilds the contents of Rooms/Room_v1_2/Room_v1_2.prefab in place. The root GameObject, its
    /// Transform, BoxCollider and RoomController (version, patch note, convention breaks, accent) and the
    /// RespawnPoint are kept; every other child is regenerated. The NavMesh is baked with the room at the
    /// origin and saved next to the prefab.
    /// </summary>
    internal static class Room3RoomBuilder
    {
        public const string Folder = "Assets/_Project/Rooms/Room_v1_2";
        public const string PrefabPath = Folder + "/Room_v1_2.prefab";
        public const string NavMeshPath = Folder + "/NavMesh_Room_v1_2.asset";

        const int NotWalkableArea = 1;

        public static void Build(MaterialLibrary m, GameObject botPrefab, AnimatorController doorController)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
            {
                throw new InvalidOperationException($"{PrefabPath} is missing. Run the scaffold builder first.");
            }

            RootIds before = RootIds.Read();
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                Populate(root, m, botPrefab, doorController);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
                if (!saved)
                {
                    throw new InvalidOperationException($"Could not save {PrefabPath}.");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            RootIds after = RootIds.Read();
            if (!before.Equals(after))
            {
                throw new InvalidOperationException($"Room_v1_2 root fileIDs changed: before {before}, after {after}.");
            }
        }

        static void Populate(GameObject root, MaterialLibrary m, GameObject botPrefab, AnimatorController doorController)
        {
            RoomController room = root.GetComponent<RoomController>();
            if (room == null)
            {
                throw new InvalidOperationException("Room_v1_2 root has no RoomController.");
            }

            Transform respawn = root.transform.Find("RespawnPoint");
            if (respawn == null)
            {
                throw new InvalidOperationException("Room_v1_2 has no RespawnPoint child.");
            }

            BuildUtil.DestroyChildrenExcept(root.transform, respawn);
            respawn.localPosition = L.Respawn;
            respawn.localRotation = Quaternion.identity;

            BoxCollider bounds = root.GetComponent<BoxCollider>();
            bounds.isTrigger = true;
            bounds.center = new Vector3(0f, L.Height / 2f, L.Length / 2f);
            bounds.size = new Vector3(L.Width - 0.1f, L.Height, L.Length);

            Transform geometry = BuildGeometry(root.transform, m);
            BuildLights(root.transform);
            BuildPedestal(root.transform, m);
            BuildFieldDressing(root.transform, m);
            BuildThresholds(root.transform, m);

            Transform routesRoot = BuildUtil.Child(root.transform, "Routes");
            Transform botsRoot = BuildUtil.Child(root.transform, "Bots");
            var bots = new List<BotController>();
            foreach (L.BotPlan plan in L.Bots)
            {
                bots.Add(BuildBot(plan, routesRoot, botsRoot, botPrefab));
            }

            BuildLink(root.transform);
            PressurePlate plate = BuildPlate(root.transform, m);
            BuildDoor(root.transform, m, doorController, plate);
            (BotSpeedKnob speed, BotRouteKnob route, BotSightKnob sight) = BuildKnobs(root.transform, bots);
            WriteSettings(room, respawn, speed, route, sight);
            BuildKillVolume(root.transform);
            Bake(geometry);
        }

        // ---------------------------------------------------------------------------------------------
        // Geometry (everything here is part of the NavMesh bake)

        static Transform BuildGeometry(Transform root, MaterialLibrary m)
        {
            Transform g = BuildUtil.Child(root, "Geometry");
            float hw = L.HalfWidth;
            float door = L.DoorWidth / 2f;
            float gate = L.GateWidth / 2f;

            BuildUtil.SolidBetween(g, "Floor", new Vector3(-hw, -0.2f, 0f), new Vector3(hw, 0f, L.Length), m.Floor);
            BuildUtil.SolidBetween(g, "Ceiling", new Vector3(-hw, L.Height, 0f), new Vector3(hw, L.Height + 0.2f, L.Length), m.Wall);
            BuildUtil.SolidBetween(g, "Wall_Left", new Vector3(-hw - L.Wall, 0f, 0f), new Vector3(-hw, L.Height, L.Length), m.Wall);
            BuildUtil.SolidBetween(g, "Wall_Right", new Vector3(hw, 0f, 0f), new Vector3(hw + L.Wall, L.Height, L.Length), m.Wall);

            WallWithDoorway(g, "EntryWall", 0f, door, m.Wall, m.Trim);
            WallWithDoorway(g, "Checkpoint", L.CheckpointZ, gate, m.Wall, m.Trim);
            WallWithDoorway(g, "ExitWall", L.ExitWallZ, door, m.Wall, m.Trim);

            // Alcove: inner side wall, the solid block behind it, and the field across its front.
            BuildUtil.SolidBetween(g, "Alcove_InnerWall", new Vector3(L.LaneFaceX, 0f, L.FieldZ - L.FieldThickness / 2f),
                new Vector3(L.AlcoveInnerFaceX, L.Height, L.AlcoveBackZ), m.Wall);
            BuildUtil.SolidBetween(g, "Alcove_BackBlock", new Vector3(L.LaneFaceX, 0f, L.AlcoveBackZ),
                new Vector3(hw, L.Height, L.ExitFaceZ), m.Wall);
            GameObject field = BuildUtil.SolidBetween(g, "SecurityField",
                new Vector3(L.AlcoveInnerFaceX, 0f, L.FieldZ - L.FieldThickness / 2f),
                new Vector3(hw, L.Height, L.FieldZ + L.FieldThickness / 2f), m.Field);
            field.isStatic = false;
            MeshRenderer fieldRenderer = field.GetComponent<MeshRenderer>();
            fieldRenderer.shadowCastingMode = ShadowCastingMode.Off;
            fieldRenderer.receiveShadows = false;

            // Left block: closes the left side of the guarded lane.
            BuildUtil.SolidBetween(g, "LeftBlock", new Vector3(-hw, 0f, L.LeftBlockFrontZ),
                new Vector3(-L.LaneFaceX, L.Height, L.ExitFaceZ), m.Wall);

            // Bake markup: bots never enter the vestibule or the doorway, and nothing walks on the roof.
            NoWalk(g, "NoWalk_SafeZone", new Vector3(-hw - 1f, -1f, -1f), new Vector3(hw + 1f, 3f, L.SafeZoneEndZ));
            NoWalk(g, "NoWalk_Exit", new Vector3(-hw - 1f, -1f, L.ExitNoWalkZ), new Vector3(hw + 1f, 3f, L.Length + 1f));
            NoWalk(g, "NoWalk_Roof", new Vector3(-hw - 1f, L.Height - 0.8f, -1f), new Vector3(hw + 1f, L.Height + 1f, L.Length + 1f));

            return g;
        }

        static void WallWithDoorway(Transform g, string wallName, float z, float halfOpening, Material wall, Material lintel)
        {
            float hw = L.HalfWidth;
            float t = L.Wall / 2f;
            BuildUtil.SolidBetween(g, wallName + "_Left", new Vector3(-hw, 0f, z - t), new Vector3(-halfOpening, L.Height, z + t), wall);
            BuildUtil.SolidBetween(g, wallName + "_Right", new Vector3(halfOpening, 0f, z - t), new Vector3(hw, L.Height, z + t), wall);
            BuildUtil.SolidBetween(g, wallName + "_Lintel", new Vector3(-halfOpening, L.DoorHeight, z - t),
                new Vector3(halfOpening, L.Height, z + t), lintel);
        }

        static void NoWalk(Transform g, string volumeName, Vector3 min, Vector3 max)
        {
            Transform t = BuildUtil.Child(g, volumeName, (min + max) * 0.5f);
            NavMeshModifierVolume volume = t.gameObject.AddComponent<NavMeshModifierVolume>();
            volume.center = Vector3.zero;
            volume.size = max - min;
            volume.area = NotWalkableArea;
        }

        // ---------------------------------------------------------------------------------------------
        // Light and dressing (never part of the bake)

        static void BuildLights(Transform root)
        {
            Transform group = BuildUtil.Child(root, "Lights");
            var warm = new Color(1f, 0.92f, 0.8f);
            var neutral = new Color(0.94f, 0.96f, 1f);
            var cool = new Color(0.8f, 0.9f, 1f);
            BuildUtil.PointLight(group, "Light_Vestibule", new Vector3(0f, 4.4f, 2f), warm, 1.5f, 9f);
            BuildUtil.PointLight(group, "Light_Hall", new Vector3(-1.5f, 4.4f, 6.5f), neutral, 1.6f, 10f);
            BuildUtil.PointLight(group, "Light_Lane", new Vector3(0f, 4.4f, 12.8f), neutral, 1.5f, 9f);
            BuildUtil.PointLight(group, "Light_Alcove", new Vector3(4.8f, 4.4f, 11.2f), cool, 1.3f, 7f);
        }

        static void BuildPedestal(Transform root, MaterialLibrary m)
        {
            GameObject pedestal = BuildUtil.Solid(root, "PatchNotePedestal", L.Pedestal, new Vector3(0.7f, 1.1f, 0.7f), m.Trim);
            pedestal.isStatic = false;
            pedestal.AddComponent<PatchNotePickup>();
            BuildUtil.Decor(pedestal.transform, "PatchNoteCard", new Vector3(0f, 0.527f, 0f), new Vector3(0.714f, 0.036f, 0.514f), m.AccentPaint);
        }

        static void BuildFieldDressing(Transform root, MaterialLibrary m)
        {
            Transform fx = BuildUtil.Child(root, "SecurityFieldDressing");
            float fieldCenterX = (L.AlcoveInnerFaceX + L.HalfWidth) / 2f;
            float fieldSpan = L.HalfWidth - L.AlcoveInnerFaceX;

            // Projector rails at floor and ceiling make the field read as a machine, not glass.
            BuildUtil.Decor(fx, "Emitter_Floor", new Vector3(fieldCenterX, 0.04f, L.FieldZ), new Vector3(fieldSpan, 0.08f, 0.34f), m.BotTrim);
            BuildUtil.Decor(fx, "Emitter_FloorGlow", new Vector3(fieldCenterX, 0.086f, L.FieldZ), new Vector3(fieldSpan, 0.012f, 0.08f),
                m.FieldGlow, castShadows: false);
            BuildUtil.Decor(fx, "Emitter_Ceiling", new Vector3(fieldCenterX, L.Height - 0.05f, L.FieldZ), new Vector3(fieldSpan, 0.1f, 0.34f), m.BotTrim);
            BuildUtil.Decor(fx, "Emitter_CeilingGlow", new Vector3(fieldCenterX, L.Height - 0.106f, L.FieldZ),
                new Vector3(fieldSpan, 0.012f, 0.08f), m.FieldGlow, castShadows: false);

            // Faint horizontal bands make the field read as an energy barrier rather than glass.
            for (int band = 1; band <= 4; band++)
            {
                BuildUtil.Decor(fx, $"Field_Band_{band}", new Vector3(fieldCenterX, band * L.Height / 5f, L.FieldZ),
                    new Vector3(fieldSpan, 0.015f, 0.03f), m.FieldGlow, castShadows: false);
            }

            // The bots' crossing: a red frame in the field and a red lane on the floor (red = bots).
            float x0 = L.LinkCenter.x - L.LinkWidth / 2f;
            float x1 = L.LinkCenter.x + L.LinkWidth / 2f;
            const float frameHeight = 2.4f;
            BuildUtil.Decor(fx, "BotGate_PostLeft", new Vector3(x0, frameHeight / 2f, L.FieldZ), new Vector3(0.05f, frameHeight, 0.05f), m.BotLane, false);
            BuildUtil.Decor(fx, "BotGate_PostRight", new Vector3(x1, frameHeight / 2f, L.FieldZ), new Vector3(0.05f, frameHeight, 0.05f), m.BotLane, false);
            BuildUtil.Decor(fx, "BotGate_Top", new Vector3(L.LinkCenter.x, frameHeight, L.FieldZ), new Vector3(L.LinkWidth + 0.05f, 0.05f, 0.05f), m.BotLane, false);
            float laneLength = L.LinkHalfLength * 2f;
            BuildUtil.Decor(fx, "BotLane_Left", new Vector3(x0, 0.006f, L.FieldZ), new Vector3(0.05f, 0.012f, laneLength), m.BotLane, false);
            BuildUtil.Decor(fx, "BotLane_Right", new Vector3(x1, 0.006f, L.FieldZ), new Vector3(0.05f, 0.012f, laneLength), m.BotLane, false);
            BuildUtil.Decor(fx, "BotLane_Out", new Vector3(L.LinkCenter.x, 0.006f, L.FieldZ - L.LinkHalfLength),
                new Vector3(L.LinkWidth + 0.05f, 0.012f, 0.05f), m.BotLane, false);
            BuildUtil.Decor(fx, "BotLane_In", new Vector3(L.LinkCenter.x, 0.006f, L.FieldZ + L.LinkHalfLength),
                new Vector3(L.LinkWidth + 0.05f, 0.012f, 0.05f), m.BotLane, false);

            // One honest sign. The settings menu lies; the walls do not.
            var signCenter = new Vector3(fieldCenterX, 3.75f, L.FieldZ - 0.22f);
            BuildUtil.Decor(fx, "Sign_Board", signCenter, new Vector3(3.3f, 0.55f, 0.05f), m.SignBoard);
            Transform textTransform = BuildUtil.Child(fx, "Sign_Text", signCenter + new Vector3(0f, 0f, -0.035f));
            // TMP adds a MeshFilter on enable if it is missing; adding it here keeps scene instances free of
            // phantom "added component" overrides.
            textTransform.gameObject.AddComponent<MeshFilter>();
            TextMeshPro text = textTransform.gameObject.AddComponent<TextMeshPro>();
            text.text = "SECURITY UNITS ONLY";
            text.alignment = TextAlignmentOptions.Center;
            text.fontStyle = FontStyles.Bold;
            text.characterSpacing = 8f;
            text.enableAutoSizing = true;
            text.fontSizeMin = 0.5f;
            text.fontSizeMax = 4f;
            text.color = new Color(1f, 0.45f, 0.38f);
            text.rectTransform.sizeDelta = new Vector2(3f, 0.38f);
        }

        static void BuildThresholds(Transform root, MaterialLibrary m)
        {
            Transform group = BuildUtil.Child(root, "Thresholds");

            // Hazard slats just past the checkpoint gate: the line bots cannot cross.
            const int slats = 6;
            float gateWidth = L.GateWidth;
            float slatWidth = gateWidth / slats;
            float depth = L.SafeZoneEndZ - (L.CheckpointZ + L.Wall / 2f);
            float z = L.CheckpointZ + L.Wall / 2f + depth / 2f;
            for (int i = 0; i < slats; i++)
            {
                float x = -gateWidth / 2f + slatWidth * (i + 0.5f);
                BuildUtil.Decor(group, $"SafeLine_{i}", new Vector3(x, 0.006f, z), new Vector3(slatWidth, 0.012f, depth),
                    i % 2 == 0 ? m.AccentPaint : m.HazardDark, false);
            }

            // Rust frame around the exit doorway (room accent), and accent bands on the lane mouth.
            float frameZ = L.ExitFaceZ - 0.03f;
            float door = L.DoorWidth / 2f;
            BuildUtil.Decor(group, "ExitFrame_Left", new Vector3(-door - 0.06f, L.DoorHeight / 2f, frameZ), new Vector3(0.12f, L.DoorHeight, 0.06f), m.AccentPaint);
            BuildUtil.Decor(group, "ExitFrame_Right", new Vector3(door + 0.06f, L.DoorHeight / 2f, frameZ), new Vector3(0.12f, L.DoorHeight, 0.06f), m.AccentPaint);
            BuildUtil.Decor(group, "LaneMouth_Left", new Vector3(-L.LaneFaceX + 0.03f, L.Height / 2f, L.LeftBlockFrontZ + 0.06f),
                new Vector3(0.06f, L.Height, 0.12f), m.AccentPaint);
            BuildUtil.Decor(group, "LaneMouth_Right", new Vector3(L.LaneFaceX - 0.03f, L.Height / 2f, L.FieldZ - L.FieldThickness / 2f + 0.06f),
                new Vector3(0.06f, L.Height, 0.12f), m.AccentPaint);
        }

        // ---------------------------------------------------------------------------------------------
        // Bots and routes

        static BotController BuildBot(L.BotPlan plan, Transform routesRoot, Transform botsRoot, GameObject botPrefab)
        {
            string letter = plan.Name.Substring(plan.Name.Length - 1);
            var routes = new List<BotRoute>();
            for (int i = 0; i < plan.Routes.Length; i++)
            {
                L.RoutePlan routePlan = plan.Routes[i];
                string language = L.LanguageNames[i].Replace(" ", "").Replace("(", "").Replace(")", "");
                Transform routeTransform = BuildUtil.Child(routesRoot, $"Route_{letter}{i}_{language}");
                var waypoints = new List<Transform>();
                for (int p = 0; p < routePlan.Points.Length; p++)
                {
                    bool parkPoint = routePlan.Park && p == routePlan.Points.Length - 1;
                    waypoints.Add(BuildUtil.Child(routeTransform, parkPoint ? "ParkPoint" : $"W{p}", routePlan.Points[p]));
                }

                BotRoute route = routeTransform.gameObject.AddComponent<BotRoute>();
                route.Configure(waypoints, routePlan.Park);
                routes.Add(route);
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(botPrefab, botsRoot);
            instance.name = plan.Name;
            instance.transform.localPosition = plan.Start;
            Vector3[] first = plan.Routes[0].Points;
            Vector3 facing = first.Length > 1 ? first[1] - first[0] : Vector3.forward;
            facing.y = 0f;
            instance.transform.localRotation = Quaternion.LookRotation(facing.sqrMagnitude > 0.01f ? facing : Vector3.forward, Vector3.up);

            BotController bot = instance.GetComponent<BotController>();
            Transform eye = instance.transform.Find($"{AnimationAssets.RigPath}/Eye")
                ?? throw new InvalidOperationException("Bot prefab has no Rig/Eye.");
            Transform trail = instance.transform.Find("TrailAnchor");
            AudioSource footsteps = instance.transform.Find("Footsteps")?.GetComponent<AudioSource>();
            bot.Configure(routes, eye, footsteps, trail, instance.GetComponent<Animator>());
            PrefabUtility.RecordPrefabInstancePropertyModifications(bot);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            return bot;
        }

        static void BuildLink(Transform root)
        {
            Transform t = BuildUtil.Child(root, "SecurityFieldLink", L.LinkCenter);
            NavMeshLink link = t.gameObject.AddComponent<NavMeshLink>();
            link.agentTypeID = 0;
            link.startPoint = new Vector3(0f, 0f, -L.LinkHalfLength);
            link.endPoint = new Vector3(0f, 0f, L.LinkHalfLength);
            link.width = L.LinkWidth;
            link.bidirectional = true;
            link.area = 0;
            link.autoUpdate = false;
        }

        // ---------------------------------------------------------------------------------------------
        // Plate, circuit and door

        static PressurePlate BuildPlate(Transform root, MaterialLibrary m)
        {
            Transform t = BuildUtil.Child(root, "PressurePlate", L.PlateCenter);
            PressurePlate plate = t.gameObject.AddComponent<PressurePlate>();
            BoxCollider trigger = t.GetComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = L.PlateTriggerCenter;
            trigger.size = L.PlateTriggerSize;
            plate.Configure(1, true, true);

            float s = L.PlateSize;
            const float rim = 0.08f;
            const float rimHeight = 0.075f;
            BuildUtil.Decor(t, "Base", new Vector3(0f, 0.03f, 0f), new Vector3(s, 0.06f, s), m.PlateBase);
            var glow = new List<Renderer>
            {
                Glow(t, "Rim_Front", new Vector3(0f, rimHeight / 2f, -(s - rim) / 2f), new Vector3(s, rimHeight, rim), m.PowerLine),
                Glow(t, "Rim_Back", new Vector3(0f, rimHeight / 2f, (s - rim) / 2f), new Vector3(s, rimHeight, rim), m.PowerLine),
                Glow(t, "Rim_Left", new Vector3(-(s - rim) / 2f, rimHeight / 2f, 0f), new Vector3(rim, rimHeight, s - 2f * rim), m.PowerLine),
                Glow(t, "Rim_Right", new Vector3((s - rim) / 2f, rimHeight / 2f, 0f), new Vector3(rim, rimHeight, s - 2f * rim), m.PowerLine),
                Glow(t, "Inlay", new Vector3(0f, 0.065f, 0f), new Vector3(s * 0.6f, 0.01f, s * 0.6f), m.PowerLine),
            };

            List<Renderer> path = BuildPowerPath(root, m);
            Transform lampGroup = BuildUtil.Child(root, "DoorLamp");
            var lamp = new List<Renderer>
            {
                Glow(lampGroup, "Lamp", new Vector3(0f, L.DoorHeight + 0.12f, L.ExitFaceZ - 0.03f), new Vector3(L.DoorWidth, 0.09f, 0.05f), m.PowerLine),
            };

            PlateVisuals visuals = t.gameObject.AddComponent<PlateVisuals>();
            visuals.Configure(plate, glow, path, lamp);
            return plate;
        }

        static Renderer Glow(Transform parent, string glowName, Vector3 center, Vector3 size, Material material) =>
            BuildUtil.Decor(parent, glowName, center, size, material, castShadows: false).GetComponent<Renderer>();

        static List<Renderer> BuildPowerPath(Transform root, MaterialLibrary m)
        {
            Transform group = BuildUtil.Child(root, "PowerLine");
            const float dash = 0.45f;
            const float gap = 0.15f;
            const float thickness = 0.07f;
            var segments = new List<Renderer>();
            foreach (Vector3[] polyline in L.PowerPath)
            {
                for (int leg = 0; leg < polyline.Length - 1; leg++)
                {
                    Vector3 a = polyline[leg];
                    Vector3 b = polyline[leg + 1];
                    float length = Vector3.Distance(a, b);
                    if (length < 0.05f)
                    {
                        continue;
                    }

                    Vector3 direction = (b - a) / length;
                    Quaternion rotation = Quaternion.LookRotation(direction, Mathf.Abs(direction.y) > 0.9f ? Vector3.forward : Vector3.up);
                    int count = Mathf.Max(1, Mathf.FloorToInt((length + gap) / (dash + gap)));
                    float used = count * dash + (count - 1) * gap;
                    float start = (length - used) / 2f;
                    for (int i = 0; i < count; i++)
                    {
                        float along = start + i * (dash + gap) + dash / 2f;
                        GameObject piece = BuildUtil.Decor(group, $"Seg_{segments.Count:00}", a + direction * along,
                            new Vector3(thickness, thickness, dash), m.PowerLine, castShadows: false);
                        piece.transform.localRotation = rotation;
                        segments.Add(piece.GetComponent<Renderer>());
                    }
                }
            }

            return segments;
        }

        static void BuildDoor(Transform root, MaterialLibrary m, AnimatorController controller, PressurePlate plate)
        {
            Transform t = BuildUtil.Child(root, "ExitDoor", L.DoorPosition);
            Door door = t.gameObject.AddComponent<Door>();
            Animator animator = t.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            BuildPanel(t, AnimationAssets.PanelLeftPath, AnimationAssets.PanelLeftClosed, m);
            BuildPanel(t, AnimationAssets.PanelRightPath, AnimationAssets.PanelRightClosed, m);

            Transform clearanceTransform = BuildUtil.Child(t, "DoorwayClearance");
            BoxCollider clearance = clearanceTransform.gameObject.AddComponent<BoxCollider>();
            clearance.isTrigger = true;
            clearance.center = new Vector3(0f, L.DoorHeight / 2f, -0.1f);
            clearance.size = new Vector3(L.DoorWidth, L.DoorHeight, 1.2f);

            AudioSource audio = t.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.loop = false;
            audio.spatialBlend = 1f;
            audio.minDistance = 2f;
            audio.maxDistance = 25f;
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/_Project/Feedback/Audio/MainAudioMixer.mixer");
            AudioMixerGroup[] world = mixer != null ? mixer.FindMatchingGroups("World") : new AudioMixerGroup[0];
            audio.outputAudioMixerGroup = world.Length > 0 ? world[0] : null;

            door.Configure(new[] { plate }, clearance, audio);

            var doorSo = new SerializedObject(door);
            doorSo.FindProperty("openClip").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Feedback/Audio/Clips/SFX_Door_Open.wav");
            doorSo.FindProperty("closeClip").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Feedback/Audio/Clips/SFX_Door_Close.wav");
            doorSo.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildPanel(Transform door, string panelName, Vector3 closedPose, MaterialLibrary m)
        {
            Transform panel = BuildUtil.Child(door, panelName, closedPose);
            GameObject leaf = BuildUtil.Solid(panel, "Leaf", Vector3.zero, new Vector3(L.DoorWidth / 2f, L.DoorHeight, 0.15f), m.DoorPanel);
            leaf.isStatic = false;
            Rigidbody body = panel.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.None;
            float edge = closedPose.x < 0f ? 0.64f : -0.64f;
            BuildUtil.Decor(panel, "Stripe", new Vector3(0f, 0.15f, -0.08f), new Vector3(L.DoorWidth / 2f - 0.1f, 0.08f, 0.02f), m.HazardDark, false);
            BuildUtil.Decor(panel, "Edge", new Vector3(edge, 0f, -0.08f), new Vector3(0.06f, L.DoorHeight - 0.2f, 0.02f), m.HazardDark, false);
        }

        // ---------------------------------------------------------------------------------------------
        // Knobs and settings

        static (BotSpeedKnob, BotRouteKnob, BotSightKnob) BuildKnobs(Transform root, IReadOnlyList<BotController> bots)
        {
            Transform group = BuildUtil.Child(root, "SecuritySystem", new Vector3(0f, 1.5f, 12.5f));
            BotSpeedKnob speed = BuildUtil.Child(group, "BotSpeedKnob").gameObject.AddComponent<BotSpeedKnob>();
            speed.Configure(bots, 1.5f, 6.5f);
            BuildUtil.SetString(speed, "trueEffect", "Speed of every bot: 0 = 1.5 m/s, 1 = 6.5 m/s (chase x1.5). Label 'Difficulty' is reversed: Easy is the fastest.");

            BotRouteKnob route = BuildUtil.Child(group, "BotRouteKnob").gameObject.AddComponent<BotRouteKnob>();
            route.Configure(bots, 3);
            BuildUtil.SetString(route, "trueEffect", "Patrol route of every bot. US: A patrols the hall. UK: A visits the alcove and leaves. Filipino: A parks on the plate.");

            BotSightKnob sight = BuildUtil.Child(group, "BotSightKnob").gameObject.AddComponent<BotSightKnob>();
            sight.Configure(bots, 7f, 12f);
            BuildUtil.SetString(sight, "trueEffect", "Sight range of every bot: Off = 7 m, On = 12 m. The red visor spotlight shows the range.");
            return (speed, route, sight);
        }

        static void WriteSettings(RoomController room, Transform respawn, BotSpeedKnob speed, BotRouteKnob route, BotSightKnob sight)
        {
            var bindings = new[]
            {
                SettingBinding.Dropdown("Difficulty", speed, new[] { "Easy", "Normal", "Hard" }, new[] { 1f, 0.5f, 0f }, 1),
                SettingBinding.Dropdown("Language", route, L.LanguageNames, new[] { 0f, 0.5f, 1f }, 0),
                SettingBinding.Toggle("Show Hints", sight, true),
            };

            var serialized = new SerializedObject(room);
            SerializedProperty settings = serialized.FindProperty("settings")
                ?? throw new InvalidOperationException("RoomController has no serialized 'settings' list.");
            settings.arraySize = bindings.Length;
            for (int i = 0; i < bindings.Length; i++)
            {
                settings.GetArrayElementAtIndex(i).boxedValue = bindings[i];
            }

            SerializedProperty respawnProperty = serialized.FindProperty("respawnPoint")
                ?? throw new InvalidOperationException("RoomController has no serialized 'respawnPoint'.");
            respawnProperty.objectReferenceValue = respawn;
            SerializedProperty toastProperty = serialized.FindProperty("firstSettingToast");
            if (toastProperty != null)
            {
                toastProperty.stringValue = "Everything is working as intended.";
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildKillVolume(Transform root)
        {
            // No gaps in this room; this only catches anything that falls through the floor.
            Transform t = BuildUtil.Child(root, "SafetyKillVolume", new Vector3(0f, -5f, L.Length / 2f));
            BoxCollider kill = t.gameObject.AddComponent<BoxCollider>();
            kill.isTrigger = true;
            kill.size = new Vector3(L.Width, 2f, L.Length);
            t.gameObject.AddComponent<KillVolume>();
        }

        // ---------------------------------------------------------------------------------------------
        // Bake

        /// <summary>
        /// Bakes the Geometry surface the same way NavMeshSurface does for CollectObjects.Children with
        /// render meshes, plus its NavMeshModifierVolumes. Done by hand because a LoadPrefabContents preview
        /// scene is not a Stage, and NavMeshSurface skips modifier volumes outside a valid Stage.
        /// Re-baking from the inspector in Prefab Mode gives the same result.
        /// </summary>
        static void Bake(Transform geometry)
        {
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
            // The runtime collector only sees the main stage, so collect in the prefab's preview scene like NavMeshSurface does.
            UnityEditor.AI.NavMeshEditorHelpers.CollectSourcesInStage(geometry, ~0, NavMeshCollectGeometry.RenderMeshes, 0, false,
                markups, false, geometry.gameObject.scene, sources);
            int meshSources = sources.Count;
            if (meshSources < 10)
            {
                throw new InvalidOperationException($"NavMesh bake collected only {meshSources} sources under Geometry.");
            }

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

            var bounds = new Bounds(new Vector3(0f, L.Height / 2f, L.Length / 2f), new Vector3(L.Width + 2f, L.Height + 3f, L.Length + 2f));
            NavMeshData data = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(surface.GetBuildSettings(), sources, bounds,
                geometry.position, geometry.rotation);
            if (data == null)
            {
                throw new InvalidOperationException("NavMesh bake returned no data.");
            }

            data.name = "NavMesh_Room_v1_2";
            surface.navMeshData = SaveKeepingGuid(data);
            Debug.Log($"[Room3Builder] Baked {meshSources} mesh sources and {sources.Count - meshSources} modifier volumes into {NavMeshPath}.");
        }

        /// <summary>
        /// Saves freshly baked data as NavMesh_Room_v1_2.asset. When the asset exists, the new bake is copied into it
        /// so its GUID stays stable; the copy is verified by comparing both triangulations.
        /// </summary>
        static NavMeshData SaveKeepingGuid(NavMeshData baked)
        {
            var existing = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshPath);
            if (existing == null)
            {
                if (AssetDatabase.LoadMainAssetAtPath(NavMeshPath) != null)
                {
                    AssetDatabase.DeleteAsset(NavMeshPath);
                }

                AssetDatabase.CreateAsset(baked, NavMeshPath);
                return baked;
            }

            (int bakedVertices, int bakedTriangles) = Triangulate(baked);
            EditorUtility.CopySerialized(baked, existing);
            existing.name = baked.name;
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssetIfDirty(existing);
            (int copiedVertices, int copiedTriangles) = Triangulate(existing);
            Object.DestroyImmediate(baked);
            if (bakedVertices == 0 || bakedVertices != copiedVertices || bakedTriangles != copiedTriangles)
            {
                throw new InvalidOperationException($"Copying the bake into {NavMeshPath} failed: baked {bakedVertices} vertices / " +
                    $"{bakedTriangles} indices, asset has {copiedVertices} / {copiedTriangles}.");
            }

            return existing;
        }

        /// <summary>Vertex and index counts of one NavMeshData, loaded alone into the (otherwise empty) editor NavMesh.</summary>
        static (int vertices, int indices) Triangulate(NavMeshData data)
        {
            NavMesh.RemoveAllNavMeshData();
            NavMeshDataInstance instance = NavMesh.AddNavMeshData(data);
            try
            {
                NavMeshTriangulation triangulation = NavMesh.CalculateTriangulation();
                return (triangulation.vertices.Length, triangulation.indices.Length);
            }
            finally
            {
                instance.Remove();
            }
        }

        /// <summary>The local file IDs of the room root objects that Main.unity overrides.</summary>
        readonly struct RootIds : IEquatable<RootIds>
        {
            readonly long gameObject;
            readonly long transform;
            readonly long collider;
            readonly long controller;

            RootIds(long gameObject, long transform, long collider, long controller)
            {
                this.gameObject = gameObject;
                this.transform = transform;
                this.collider = collider;
                this.controller = controller;
            }

            public static RootIds Read()
            {
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                return new RootIds(Id(root), Id(root.transform), Id(root.GetComponent<BoxCollider>()), Id(root.GetComponent<RoomController>()));
            }

            static long Id(Object target)
            {
                if (target == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(target, out string _, out long id))
                {
                    return 0;
                }

                return id;
            }

            public bool Equals(RootIds other) => gameObject == other.gameObject && transform == other.transform
                && collider == other.collider && controller == other.controller && gameObject != 0;

            public override bool Equals(object obj) => obj is RootIds other && Equals(other);
            public override int GetHashCode() => HashCode.Combine(gameObject, transform, collider, controller);
            public override string ToString() => $"(go {gameObject}, transform {transform}, collider {collider}, room {controller})";
        }
    }
}
