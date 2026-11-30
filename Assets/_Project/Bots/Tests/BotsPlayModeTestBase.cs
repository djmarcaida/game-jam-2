using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using KnownIssues.Core;

namespace KnownIssues.Bots.Tests
{
    /// <summary>
    /// Shared PlayMode setup: starts and ends every test with no player, room or bot left over from another
    /// fixture, restores the time scale, and disposes the test world. Tests stay independent of run order.
    /// </summary>
    public abstract class BotsPlayModeTestBase
    {
        static int cleanSceneCounter;

        readonly List<Action> cleanups = new List<Action>();
        float originalTimeScale = 1f;

        internal BotTestWorld World { get; set; }

        [UnitySetUp]
        public IEnumerator BaseSetUp()
        {
            originalTimeScale = Time.timeScale;
            yield return RemoveGameplayScenes();
        }

        [UnityTearDown]
        public IEnumerator BaseTearDown()
        {
            Time.timeScale = originalTimeScale;
            for (int i = cleanups.Count - 1; i >= 0; i--)
            {
                cleanups[i]();
            }

            cleanups.Clear();
            World?.Dispose();
            World = null;
            yield return RemoveGameplayScenes();
        }

        protected void UseTimeScale(float scale) => Time.timeScale = scale;

        /// <summary>Runs when the test ends, before the world is destroyed. Use it to unsubscribe from events.</summary>
        protected void OnTearDown(Action cleanup) => cleanups.Add(cleanup);

        /// <summary>Waits in game time until the condition holds or the timeout passes. The test asserts the outcome.</summary>
        protected static IEnumerator WaitForCondition(Func<bool> condition, float timeoutGameSeconds)
        {
            float end = Time.time + timeoutGameSeconds;
            while (!condition() && Time.time < end)
            {
                yield return null;
            }
        }

        /// <summary>Waits until every bot's agent is on the NavMesh (Start has run).</summary>
        protected static IEnumerator WaitUntilReady(params BotController[] bots)
        {
            yield return WaitForCondition(() => AllReady(bots), 3f);
            foreach (BotController bot in bots)
            {
                Assert.That(bot.enabled, Is.True, "The bot disabled itself, probably because it found no NavMesh.");
                Assert.That(bot.GetComponent<NavMeshAgent>().isOnNavMesh, Is.True, "The bot's agent never reached the NavMesh.");
            }
        }

        /// <summary>Marks each point visited once the bot gets within the radius, until all are visited or time runs out.</summary>
        protected static IEnumerator TrackVisits(BotController bot, IReadOnlyList<Vector3> points, bool[] visited,
            float radius, float timeoutGameSeconds)
        {
            float end = Time.time + timeoutGameSeconds;
            while (Time.time < end)
            {
                bool all = true;
                for (int i = 0; i < points.Count; i++)
                {
                    if (Flat(bot.transform.position, points[i]) <= radius)
                    {
                        visited[i] = true;
                    }

                    all &= visited[i];
                }

                if (all)
                {
                    yield break;
                }

                yield return null;
            }
        }

        protected static float Flat(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        static bool AllReady(BotController[] bots)
        {
            foreach (BotController bot in bots)
            {
                if (bot == null || !bot.GetComponent<NavMeshAgent>().isOnNavMesh)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Unloads any scene that still holds a player, room or bot (for example a sandbox loaded by an earlier
        /// fixture), after parking the test in a fresh empty scene so a loaded scene always remains.
        /// </summary>
        protected static IEnumerator RemoveGameplayScenes()
        {
            var offenders = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && HoldsGameplay(scene))
                {
                    offenders.Add(scene);
                }
            }

            if (offenders.Count == 0)
            {
                yield break;
            }

            Scene clean = SceneManager.CreateScene($"BotsTestsClean_{cleanSceneCounter++}");
            SceneManager.SetActiveScene(clean);
            foreach (Scene scene in offenders)
            {
                yield return SceneManager.UnloadSceneAsync(scene);
            }
        }

        static bool HoldsGameplay(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.GetComponentInChildren<PlayerMotor>(true) != null
                    || root.GetComponentInChildren<RoomController>(true) != null
                    || root.GetComponentInChildren<BotController>(true) != null)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
