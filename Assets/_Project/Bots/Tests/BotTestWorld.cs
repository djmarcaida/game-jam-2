using System;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using KnownIssues.Core;
using Object = UnityEngine.Object;

namespace KnownIssues.Bots.Tests
{
    /// <summary>
    /// A small throwaway world for PlayMode tests: a flat floor plus optional boxes, baked into a real NavMesh at
    /// runtime, with factories for routes, bots, a player, plates and doors. Everything it creates is destroyed by
    /// <see cref="Dispose"/>. Bake first, then create bots, so no agent starts without a NavMesh.
    /// </summary>
    internal sealed class BotTestWorld : IDisposable
    {
        const float FloorHalfSize = 40f;

        readonly List<GameObject> tracked = new List<GameObject>();
        readonly NavMeshSurface surface;
        bool baked;

        public BotTestWorld()
        {
            var geometry = Track(new GameObject("BotTestWorld_Geometry"));
            surface = geometry.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            Root = geometry.transform;
            AddBox("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(FloorHalfSize * 2f, 1f, FloorHalfSize * 2f));
        }

        public Transform Root { get; }

        /// <summary>Adds a solid box (floor, wall...) to the geometry that gets baked. Call before <see cref="Bake"/>.</summary>
        public GameObject AddBox(string name, Vector3 center, Vector3 size)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(Root, false);
            box.transform.position = center;
            box.transform.localScale = size;
            return box;
        }

        public void Bake()
        {
            // Boxes were moved and scaled after CreatePrimitive. Push those transforms into the physics scene now,
            // otherwise a line-of-sight cast before the first physics step still sees a 1 m cube at the origin.
            Physics.SyncTransforms();
            surface.BuildNavMesh();
            baked = true;
            Assert.That(NavMesh.SamplePosition(new Vector3(0f, 0f, 0f), out _, 1f, NavMesh.AllAreas), Is.True,
                "The runtime NavMesh bake produced no walkable surface at the origin.");
        }

        public BotRoute CreateRoute(bool parkAtEnd, params Vector3[] points)
        {
            var go = Track(new GameObject(parkAtEnd ? "ParkRoute" : "Route"));
            var waypoints = new List<Transform>();
            for (int i = 0; i < points.Length; i++)
            {
                var wp = new GameObject($"Waypoint{i}").transform;
                wp.SetParent(go.transform, false);
                wp.position = points[i];
                waypoints.Add(wp);
            }

            var route = go.AddComponent<BotRoute>();
            route.Configure(waypoints, parkAtEnd);
            return route;
        }

        /// <summary>Builds a bot exactly like the prefab: agent off, trigger capsule, configured before it wakes up.</summary>
        public BotController CreateBot(Vector3 position, IReadOnlyList<BotRoute> routes, bool withFootsteps = false)
        {
            Assert.That(baked, Is.True, "Bake the NavMesh before creating bots.");
            var go = Track(new GameObject("TestBot"));
            go.SetActive(false);
            go.transform.position = position;

            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.isTrigger = true;
            capsule.radius = 0.4f;
            capsule.height = 1.8f;
            capsule.center = new Vector3(0f, 0.9f, 0f);

            var agent = go.AddComponent<NavMeshAgent>();
            agent.enabled = false;
            var bot = go.AddComponent<BotController>();

            AudioSource footsteps = null;
            if (withFootsteps)
            {
                var child = new GameObject("Footsteps");
                child.transform.SetParent(go.transform, false);
                footsteps = child.AddComponent<AudioSource>();
                footsteps.playOnAwake = false;
            }

            bot.Configure(routes, null, footsteps, null, null);
            go.SetActive(true);
            return bot;
        }

        /// <summary>Builds a player like the Player prefab: camera child first, then controller, motor, integrity.</summary>
        public PlayerIntegrity CreatePlayer(Vector3 feetPosition)
        {
            var go = Track(new GameObject("TestPlayer"));
            go.SetActive(false);
            go.transform.position = feetPosition;

            var cameraObject = new GameObject("Camera");
            cameraObject.transform.SetParent(go.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            cameraObject.AddComponent<Camera>().enabled = false;

            var controller = go.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.4f;
            controller.center = new Vector3(0f, 0.9f, 0f);

            go.AddComponent<PlayerMotor>();
            var integrity = go.AddComponent<PlayerIntegrity>();
            go.SetActive(true);
            return integrity;
        }

        public PressurePlate CreatePlate(Vector3 floorCenter, Vector3 size, int requiredCount = 1,
            bool countBots = true, bool countPlayer = true)
        {
            var go = Track(new GameObject("TestPlate"));
            go.SetActive(false);
            go.transform.position = floorCenter;
            var plate = go.AddComponent<PressurePlate>();
            var box = go.GetComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, size.y * 0.5f, 0f);
            box.size = size;
            plate.Configure(requiredCount, countBots, countPlayer);
            go.SetActive(true);
            return plate;
        }

        public Door CreateDoor(params PressurePlate[] plates)
        {
            var go = Track(new GameObject("TestDoor"));
            go.SetActive(false);
            var door = go.AddComponent<Door>();
            door.Configure(plates, null, null);
            go.SetActive(true);
            return door;
        }

        public T CreateComponent<T>(string name) where T : Component
        {
            var go = Track(new GameObject(name));
            return go.AddComponent<T>();
        }

        public void Dispose()
        {
            for (int i = tracked.Count - 1; i >= 0; i--)
            {
                if (tracked[i] != null)
                {
                    Object.DestroyImmediate(tracked[i]);
                }
            }

            tracked.Clear();
        }

        GameObject Track(GameObject go)
        {
            tracked.Add(go);
            return go;
        }
    }
}
