using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using KnownIssues.Core;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using L = KnownIssues.Bots.EditorTools.Room3Layout;

namespace KnownIssues.Bots.EditorTools
{
    /// <summary>
    /// Opens Sandbox_P2_Bots, moves the LevelExit beyond the door, then checks the baked puzzle with
    /// NavMesh queries. Throws if any check fails so a batch run exits non-zero.
    /// </summary>
    internal static class Room3SelfCheck
    {
        public const string SandboxPath = "Assets/_Project/Scenes/Sandbox/Sandbox_P2_Bots.unity";
        const float PlateClearance = 0.8f;
        const float RespawnClearance = 4f;

        public static string AdjustSandboxAndVerify()
        {
            Scene scene = EditorSceneManager.OpenScene(SandboxPath, OpenSceneMode.Single);
            RoomController room = FindRoom();
            AdjustSandbox(scene, room);

            var failures = new List<string>();
            var report = new StringBuilder();
            report.Append($"[Room3Builder] Room v1.2: length {L.Length} m");

            NavMeshLink link = PrepareNavMesh(room, failures);
            if (link != null)
            {
                CheckPaths(room, link, failures, report);
            }

            CheckRoutes(room, failures, report);
            CheckBots(room, failures, report);
            CheckSettings(room, failures);

            if (failures.Count > 0)
            {
                throw new InvalidOperationException("[Room3Builder] Self-check FAILED:\n - " + string.Join("\n - ", failures));
            }

            report.Append(". Self-check passed.");
            return report.ToString();
        }

        static RoomController FindRoom()
        {
            RoomController[] rooms = Object.FindObjectsByType<RoomController>(FindObjectsInactive.Include)
                .Where(r => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(r.gameObject) == Room3RoomBuilder.PrefabPath)
                .ToArray();
            if (rooms.Length != 1)
            {
                throw new InvalidOperationException($"{SandboxPath} must hold exactly one Room_v1_2 instance, found {rooms.Length}.");
            }

            if (Quaternion.Angle(rooms[0].transform.rotation, Quaternion.identity) > 0.01f)
            {
                throw new InvalidOperationException("The Room_v1_2 instance in the sandbox must not be rotated.");
            }

            return rooms[0];
        }

        /// <summary>The LevelExit sits beyond the door so reaching it proves the player got through.</summary>
        static void AdjustSandbox(Scene scene, RoomController room)
        {
            float roomZ = room.transform.position.z;
            LevelExit[] exits = Object.FindObjectsByType<LevelExit>(FindObjectsInactive.Include);
            if (exits.Length != 1)
            {
                throw new InvalidOperationException($"{SandboxPath} must hold exactly one LevelExit, found {exits.Length}.");
            }

            float vestibuleStart = L.ExitWallZ + L.Wall / 2f;
            float depth = (L.Length - vestibuleStart) - 0.15f;
            exits[0].transform.position = new Vector3(0f, L.Height / 2f, roomZ + vestibuleStart + 0.05f + depth / 2f);
            BoxCollider trigger = exits[0].GetComponent<BoxCollider>();
            if (trigger != null)
            {
                trigger.isTrigger = true;
                trigger.center = Vector3.zero;
                trigger.size = new Vector3(L.Width, L.Height, depth);
            }

            GameObject endCap = scene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .Where(t => t.name == "EndCap")
                .Select(t => t.gameObject)
                .FirstOrDefault();
            if (endCap != null)
            {
                Vector3 p = endCap.transform.position;
                endCap.transform.position = new Vector3(p.x, p.y, roomZ + L.Length);
            }

            // Drop overrides left behind by earlier rebuilds (their targets no longer exist).
            GameObject instanceRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(room.gameObject);
            if (instanceRoot != null)
            {
                PrefabUtility.RemoveUnusedOverrides(new[] { instanceRoot }, InteractionMode.AutomatedAction);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            {
                throw new InvalidOperationException($"Could not save {SandboxPath}.");
            }
        }

        static NavMeshLink PrepareNavMesh(RoomController room, List<string> failures)
        {
            NavMeshSurface[] surfaces = room.GetComponentsInChildren<NavMeshSurface>(true);
            var expected = AssetDatabase.LoadAssetAtPath<NavMeshData>(Room3RoomBuilder.NavMeshPath);
            if (surfaces.Length != 1 || surfaces[0].gameObject.name != "Geometry")
            {
                failures.Add($"expected one NavMeshSurface on Geometry, found {surfaces.Length}");
                return null;
            }

            if (expected == null || surfaces[0].navMeshData != expected)
            {
                failures.Add($"the Geometry surface does not use {Room3RoomBuilder.NavMeshPath}");
                return null;
            }

            surfaces[0].RemoveData();
            surfaces[0].AddData();

            NavMeshLink[] links = room.GetComponentsInChildren<NavMeshLink>(true);
            if (links.Length != 1)
            {
                failures.Add($"expected one NavMeshLink, found {links.Length}");
                return null;
            }

            NavMeshLink link = links[0];
            if (!link.bidirectional || link.width < 1.2f)
            {
                failures.Add($"the field link must be bidirectional and >= 1.2 m wide (width {link.width})");
            }

            link.UpdateLink();
            return link;
        }

        static void CheckPaths(RoomController room, NavMeshLink link, List<string> failures, StringBuilder report)
        {
            Vector3 hall = World(room, L.HallProbe);
            Vector3 plate = World(room, L.PlateCenter);
            Vector3 lane = World(room, L.LaneProbe);

            int toPlate = PathCorners(hall, plate, out NavMeshPathStatus plateStatus);
            if (plateStatus != NavMeshPathStatus.PathComplete)
            {
                failures.Add($"no complete path from the hall to the plate through the link ({plateStatus})");
            }

            int toLane = PathCorners(hall, lane, out NavMeshPathStatus laneStatus);
            if (laneStatus != NavMeshPathStatus.PathComplete)
            {
                failures.Add($"no complete path from the hall to the door lane ({laneStatus})");
            }

            link.enabled = false;
            try
            {
                PathCorners(hall, plate, out NavMeshPathStatus islandIn);
                PathCorners(plate, hall, out NavMeshPathStatus islandOut);
                if (islandIn == NavMeshPathStatus.PathComplete || islandOut == NavMeshPathStatus.PathComplete)
                {
                    failures.Add("the alcove is reachable without the NavMeshLink: the field does not cut the NavMesh");
                }
            }
            finally
            {
                link.enabled = true;
                link.UpdateLink();
            }

            if (NavMesh.SamplePosition(World(room, L.Respawn), out NavMeshHit safeHit, 2.5f, NavMesh.AllAreas))
            {
                failures.Add($"bots can reach the vestibule (NavMesh at {Local(room, safeHit.position)} near the respawn point)");
            }

            Vector3 beyondDoor = World(room, new Vector3(0f, 0f, L.ExitWallZ + 0.6f));
            if (NavMesh.SamplePosition(beyondDoor, out NavMeshHit exitHit, 0.5f, NavMesh.AllAreas))
            {
                failures.Add($"bots can walk through the exit doorway (NavMesh at {Local(room, exitHit.position)})");
            }

            report.Append($"; path corners hall->plate {toPlate}, hall->lane {toLane}; alcove is an island without the link");
        }

        static void CheckRoutes(RoomController room, List<string> failures, StringBuilder report)
        {
            Transform routesRoot = room.transform.Find("Routes");
            BotRoute[] routes = routesRoot != null ? routesRoot.GetComponentsInChildren<BotRoute>(true) : Array.Empty<BotRoute>();
            int expectedRoutes = L.Bots.Sum(b => b.Routes.Length);
            if (routes.Length != expectedRoutes)
            {
                failures.Add($"expected {expectedRoutes} routes, found {routes.Length}");
            }

            PressurePlate plate = room.GetComponentInChildren<PressurePlate>(true);
            BoxCollider plateBox = plate != null ? plate.GetComponent<BoxCollider>() : null;
            if (plateBox == null)
            {
                failures.Add("no PressurePlate with a BoxCollider in the room");
                return;
            }

            Vector3 respawn = World(room, L.Respawn);
            Vector3 hall = World(room, L.HallProbe);
            var parkersPerLanguage = new int[L.LanguageNames.Length];
            float closestNonParking = float.PositiveInfinity;

            foreach (BotRoute route in routes)
            {
                int language = LanguageOf(route.name);
                for (int i = 0; i < route.Count; i++)
                {
                    Vector3 point = route.GetPoint(i);
                    if (!NavMesh.SamplePosition(point, out NavMeshHit hit, 0.5f, NavMesh.AllAreas) || Flat(hit.position - point) > 0.2f)
                    {
                        failures.Add($"{route.name} waypoint {i} at {Local(room, point)} is not on the NavMesh");
                        continue;
                    }

                    PathCorners(hall, point, out NavMeshPathStatus status);
                    if (status != NavMeshPathStatus.PathComplete)
                    {
                        failures.Add($"{route.name} waypoint {i} is not reachable from the hall ({status})");
                    }

                    if (Flat(point - respawn) < RespawnClearance)
                    {
                        failures.Add($"{route.name} waypoint {i} is closer than {RespawnClearance} m to the respawn point");
                    }
                }

                bool endsOnPlate = route.ParksAtEnd && Inside(plateBox, route.GetPoint(route.Count - 1));
                if (route.ParksAtEnd && !endsOnPlate)
                {
                    failures.Add($"{route.name} parks outside the plate trigger");
                }

                if (endsOnPlate && language >= 0)
                {
                    parkersPerLanguage[language]++;
                }

                if (!route.ParksAtEnd)
                {
                    closestNonParking = Mathf.Min(closestNonParking, ClosestApproach(route, plateBox));
                }
            }

            for (int language = 0; language < parkersPerLanguage.Length; language++)
            {
                int expected = language == L.ParkingLanguage ? 1 : 0;
                if (parkersPerLanguage[language] != expected)
                {
                    failures.Add($"{L.LanguageNames[language]} parks {parkersPerLanguage[language]} bots on the plate, expected {expected}");
                }
            }

            if (closestNonParking < PlateClearance)
            {
                failures.Add($"a non-parking route passes {closestNonParking:0.00} m from the plate trigger (needs >= {PlateClearance} m)");
            }

            report.Append($"; {routes.Length} routes, park point inside the plate trigger, closest non-parking approach to the plate {closestNonParking:0.00} m");
        }

        static void CheckBots(RoomController room, List<string> failures, StringBuilder report)
        {
            BotController[] bots = room.GetComponentsInChildren<BotController>(true);
            if (bots.Length != L.Bots.Length)
            {
                failures.Add($"expected {L.Bots.Length} bots, found {bots.Length}");
            }

            foreach (BotController bot in bots)
            {
                if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(bot.gameObject) != BotPrefabBuilder.PrefabPath)
                {
                    failures.Add($"{bot.name} is not an instance of {BotPrefabBuilder.PrefabPath}");
                }

                if (!Mathf.Approximately(bot.ContactDamage, BotPrefabBuilder.ContactDamage))
                {
                    failures.Add($"{bot.name} deals {bot.ContactDamage} contact damage, expected {BotPrefabBuilder.ContactDamage}");
                }

                NavMeshAgent agent = bot.GetComponent<NavMeshAgent>();
                if (agent == null || agent.enabled)
                {
                    failures.Add($"{bot.name} must have a disabled NavMeshAgent");
                }

                if (!NavMesh.SamplePosition(bot.transform.position, out NavMeshHit _, 0.5f, NavMesh.AllAreas))
                {
                    failures.Add($"{bot.name} does not start on the NavMesh");
                }
            }

            report.Append($"; {bots.Length} bots");
        }

        static void CheckSettings(RoomController room, List<string> failures)
        {
            string[] labels = { "Difficulty", "Language", "Show Hints" };
            if (room.SettingCount != labels.Length)
            {
                failures.Add($"expected {labels.Length} settings, found {room.SettingCount}");
                return;
            }

            for (int i = 0; i < labels.Length; i++)
            {
                SettingBinding binding = room.GetSetting(i);
                if (binding.Label != labels[i] || binding.Target == null)
                {
                    failures.Add($"setting {i} should be '{labels[i]}' with a target, found '{binding.Label}'");
                }

                foreach (string problem in binding.FindProblems())
                {
                    failures.Add($"setting '{binding.Label}': {problem}");
                }
            }

            if (!(room.GetSetting(0).Target is BotSpeedKnob) || !(room.GetSetting(1).Target is BotRouteKnob)
                || !(room.GetSetting(2).Target is BotSightKnob))
            {
                failures.Add("settings must drive BotSpeedKnob, BotRouteKnob and BotSightKnob in that order");
            }
        }

        // ---------------------------------------------------------------------------------------------

        static int PathCorners(Vector3 from, Vector3 to, out NavMeshPathStatus status)
        {
            if (!NavMesh.SamplePosition(from, out NavMeshHit start, 1f, NavMesh.AllAreas)
                || !NavMesh.SamplePosition(to, out NavMeshHit end, 1f, NavMesh.AllAreas))
            {
                status = NavMeshPathStatus.PathInvalid;
                return 0;
            }

            var path = new NavMeshPath();
            NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path);
            status = path.status;
            return path.corners.Length;
        }

        /// <summary>Closest horizontal approach of the NavMesh path along a looping route to the box.</summary>
        static float ClosestApproach(BotRoute route, BoxCollider box)
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i < route.Count; i++)
            {
                Vector3 a = route.GetPoint(i);
                Vector3 b = route.GetPoint((i + 1) % route.Count);
                var path = new NavMeshPath();
                if (!NavMesh.CalculatePath(a, b, NavMesh.AllAreas, path) || path.corners.Length == 0)
                {
                    best = Mathf.Min(best, DistanceToBox(box, a));
                    continue;
                }

                Vector3[] corners = path.corners;
                for (int c = 0; c < corners.Length - 1; c++)
                {
                    float length = Vector3.Distance(corners[c], corners[c + 1]);
                    int steps = Mathf.Max(1, Mathf.CeilToInt(length / 0.05f));
                    for (int s = 0; s <= steps; s++)
                    {
                        best = Mathf.Min(best, DistanceToBox(box, Vector3.Lerp(corners[c], corners[c + 1], s / (float)steps)));
                    }
                }
            }

            return best;
        }

        static float DistanceToBox(BoxCollider box, Vector3 world)
        {
            Vector3 local = box.transform.InverseTransformPoint(world) - box.center;
            Vector3 half = box.size * 0.5f;
            float dx = Mathf.Max(0f, Mathf.Abs(local.x) - half.x);
            float dz = Mathf.Max(0f, Mathf.Abs(local.z) - half.z);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        static bool Inside(BoxCollider box, Vector3 world)
        {
            Vector3 local = box.transform.InverseTransformPoint(world + Vector3.up * 0.05f) - box.center;
            Vector3 half = box.size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        /// <summary>Route objects are named Route_{bot}{language}_{name} by the builder.</summary>
        static int LanguageOf(string routeName)
        {
            const string prefix = "Route_";
            if (routeName.StartsWith(prefix) && routeName.Length > prefix.Length + 1 && char.IsDigit(routeName[prefix.Length + 1]))
            {
                return routeName[prefix.Length + 1] - '0';
            }

            return -1;
        }

        static Vector3 World(RoomController room, Vector3 local) => room.transform.TransformPoint(local);

        static Vector3 Local(RoomController room, Vector3 world) => room.transform.InverseTransformPoint(world);

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }
}
