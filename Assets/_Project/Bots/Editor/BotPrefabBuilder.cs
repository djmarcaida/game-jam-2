using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace KnownIssues.Bots.EditorTools
{
    /// <summary>
    /// Builds Bots/Prefabs/Bot.prefab from primitives: a dark graphite capsule with a red visor, a red
    /// status band and beacon (readable from behind), and a red sight spotlight at the visor.
    /// The prefab root is edited in place on later runs so its fileIDs, and every nested instance, survive.
    ///
    /// Hierarchy:
    ///   Bot (NavMeshAgent [disabled], BotController, trigger CapsuleCollider, Animator, BotVisuals)
    ///     Rig (animated: bob, lean, sway)
    ///       Body, Skirt, Band, Beacon, VisorHousing, Visor
    ///       Eye (line-of-sight origin)
    ///         SightLight (spot)
    ///     TrailAnchor (P4 trail particle)
    ///     Footsteps (AudioSource, P4 clip)
    /// The prefab holds no routes: rooms give each instance its routes through BotController.Configure.
    /// </summary>
    internal static class BotPrefabBuilder
    {
        public const string Folder = "Assets/_Project/Bots/Prefabs";
        public const string PrefabPath = Folder + "/Bot.prefab";

        public const float EyeHeight = 1.5f;
        public const float ContactDamage = 50f;

        public static GameObject Build(MaterialLibrary materials, AnimatorController controller)
        {
            BuildUtil.EnsureFolder(Folder);
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
            GameObject root = exists ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject("Bot");
            try
            {
                Populate(root, materials, controller);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
                if (!saved)
                {
                    throw new InvalidOperationException($"Could not save {PrefabPath}.");
                }
            }
            finally
            {
                if (exists)
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
                else
                {
                    Object.DestroyImmediate(root);
                }
            }

            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }

        static void Populate(GameObject root, MaterialLibrary m, AnimatorController controller)
        {
            root.name = "Bot";
            BuildUtil.DestroyChildrenExcept(root.transform);

            // --- Visual rig (animated by Bot.controller) -------------------------------------------
            Transform rig = BuildUtil.Child(root.transform, AnimationAssets.RigPath);
            BuildUtil.Decor(PrimitiveType.Capsule, rig, "Body", new Vector3(0f, 1.0f, 0f), new Vector3(0.9f, 0.8f, 0.9f), m.BotShell);
            BuildUtil.Decor(PrimitiveType.Cylinder, rig, "Skirt", new Vector3(0f, 0.2f, 0f), new Vector3(0.78f, 0.06f, 0.78f), m.BotTrim);
            GameObject band = BuildUtil.Decor(PrimitiveType.Cylinder, rig, "Band", new Vector3(0f, 1.05f, 0f),
                new Vector3(0.94f, 0.035f, 0.94f), m.BotSignal);
            GameObject beacon = BuildUtil.Decor(PrimitiveType.Sphere, rig, "Beacon", new Vector3(0f, 1.86f, -0.08f),
                new Vector3(0.13f, 0.13f, 0.13f), m.BotSignal);
            BuildUtil.Decor(rig, "VisorHousing", new Vector3(0f, EyeHeight, 0.3f), new Vector3(0.56f, 0.24f, 0.24f), m.BotTrim);
            GameObject visor = BuildUtil.Decor(rig, "Visor", new Vector3(0f, EyeHeight, 0.43f), new Vector3(0.48f, 0.09f, 0.04f),
                m.BotSignal, castShadows: false);

            Transform eye = BuildUtil.Child(rig, "Eye", new Vector3(0f, EyeHeight, 0.46f));
            Transform sightTransform = BuildUtil.Child(eye, "SightLight", new Vector3(0f, 0f, 0.02f));
            sightTransform.localRotation = Quaternion.Euler(Mathf.Atan2(EyeHeight, 12f) * Mathf.Rad2Deg, 0f, 0f);
            Light sight = sightTransform.gameObject.AddComponent<Light>();
            sight.type = LightType.Spot;
            sight.color = MaterialLibrary.BotRed;
            sight.intensity = 3f;
            sight.range = 12f;
            sight.spotAngle = 120f;
            sight.innerSpotAngle = 54f;
            sight.shadows = LightShadows.Hard;
            sight.shadowNearPlane = 0.1f;
            sight.renderMode = LightRenderMode.ForcePixel;

            // --- P4 hooks --------------------------------------------------------------------------
            Transform trail = BuildUtil.Child(root.transform, "TrailAnchor", new Vector3(0f, 0.6f, -0.4f));
            var trailPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Feedback/Prefabs/FX_BotTrail.prefab");
            if (trailPrefab != null)
            {
                var trailFx = (GameObject)PrefabUtility.InstantiatePrefab(trailPrefab, trail);
                trailFx.transform.localPosition = Vector3.zero;
                trailFx.transform.localRotation = Quaternion.identity;
            }

            Transform footstepsTransform = BuildUtil.Child(root.transform, "Footsteps", new Vector3(0f, 0.1f, 0f));
            AudioSource footsteps = footstepsTransform.gameObject.AddComponent<AudioSource>();
            footsteps.playOnAwake = false;
            footsteps.loop = true;
            footsteps.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Feedback/Audio/Clips/Loop_Bot_Footsteps.wav");
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/_Project/Feedback/Audio/MainAudioMixer.mixer");
            AudioMixerGroup[] world = mixer != null ? mixer.FindMatchingGroups("World") : new AudioMixerGroup[0];
            footsteps.outputAudioMixerGroup = world.Length > 0 ? world[0] : null;
            footsteps.spatialBlend = 1f;
            footsteps.rolloffMode = AudioRolloffMode.Linear;
            footsteps.minDistance = 1.5f;
            footsteps.maxDistance = 22f;
            footsteps.dopplerLevel = 0f;

            // --- Root components ---------------------------------------------------------------------
            CapsuleCollider body = BuildUtil.GetOrAdd<CapsuleCollider>(root);
            body.isTrigger = true;
            body.center = new Vector3(0f, 1f, 0f);
            body.radius = 0.5f;
            body.height = 2f;
            body.direction = 1;

            Animator animator = BuildUtil.GetOrAdd<Animator>(root);
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            animator.updateMode = AnimatorUpdateMode.Normal;

            BotController bot = BuildUtil.GetOrAdd<BotController>(root);
            NavMeshAgent agent = BuildUtil.GetOrAdd<NavMeshAgent>(root);
            agent.agentTypeID = 0;
            agent.radius = 0.5f;
            agent.height = 2f;
            agent.baseOffset = 0f;
            agent.speed = 4f;
            agent.acceleration = 30f;
            agent.angularSpeed = 720f;
            agent.stoppingDistance = 0.05f;
            agent.autoBraking = true;
            agent.autoTraverseOffMeshLink = false;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
            agent.enabled = false;

            ConfigureWithoutRoutes(bot, eye, footsteps, trail, animator);

            // Two hits respawn the player (100 integrity), so a chase at Normal or Easy is practically lethal.
            BuildUtil.SetFloat(bot, "contactDamage", ContactDamage);

            BotVisuals visuals = BuildUtil.GetOrAddWithDefaults<BotVisuals>(root);
            visuals.Configure(bot, new[]
            {
                visor.GetComponent<Renderer>(), band.GetComponent<Renderer>(), beacon.GetComponent<Renderer>(),
            }, sight);

            foreach (Renderer part in rig.GetComponentsInChildren<Renderer>())
            {
                part.lightProbeUsage = LightProbeUsage.Off;
            }
        }

        /// <summary>
        /// BotController.Configure needs at least one route, but a route inside the prefab would move with the
        /// bot. Configure with a throwaway route, then empty the routes list so rooms supply their own.
        /// </summary>
        static void ConfigureWithoutRoutes(BotController bot, Transform eye, AudioSource footsteps, Transform trail, Animator animator)
        {
            var temp = new GameObject("TempRoute");
            try
            {
                BotRoute route = temp.AddComponent<BotRoute>();
                route.Configure(new[] { temp.transform }, false);
                bot.Configure(new List<BotRoute> { route }, eye, footsteps, trail, animator);
                ClearRouteReferences(bot, route);
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
        }

        static void ClearRouteReferences(BotController bot, BotRoute route)
        {
            var serialized = new SerializedObject(bot);
            SerializedProperty iterator = serialized.GetIterator();
            bool cleared = false;
            while (iterator.Next(true))
            {
                if (!iterator.isArray || iterator.propertyType != SerializedPropertyType.Generic || iterator.arraySize == 0)
                {
                    continue;
                }

                SerializedProperty first = iterator.GetArrayElementAtIndex(0);
                if (first.propertyType == SerializedPropertyType.ObjectReference && first.objectReferenceValue == route)
                {
                    iterator.arraySize = 0;
                    cleared = true;
                    break;
                }
            }

            if (!cleared)
            {
                throw new InvalidOperationException("Could not find BotController's serialized routes list to clear it.");
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
