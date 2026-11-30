using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using KnownIssues.Core;

namespace KnownIssues.Bots.Tests
{
    /// <summary>
    /// Sensing, chasing and contact damage. The bot stands still facing +Z (a one-waypoint route at its own
    /// position) and the player stands 8 m ahead, so the only variable in each test is the thing under test.
    /// </summary>
    public sealed class BotChaseTests : BotsPlayModeTestBase
    {
        static readonly Vector3 BotStart = Vector3.zero;
        static readonly Vector3 PlayerStart = new Vector3(0f, 0.05f, 8f);

        BotController bot;
        PlayerIntegrity integrity;
        GameObject wall;
        readonly List<BotState> states = new List<BotState>();
        readonly List<(float amount, float botDistance)> hits = new List<(float, float)>();
        float integrityWhenBackToPatrol = -1f;

        [UnityTest]
        public IEnumerator PlayerInSightAndRange_StartsAChase_ReachingThePlayerDamagesThemAndReturnsToPatrol()
        {
            yield return BuildScene(withWall: false);

            yield return WaitForCondition(() => integrityWhenBackToPatrol >= 0f, 15f);

            Assert.That(states.Count, Is.GreaterThanOrEqualTo(2), "The bot should chase, then go back to Patrol after the hit.");
            Assert.That(states[0], Is.EqualTo(BotState.Chase), "Seeing the player starts a chase.");
            Assert.That(states[1], Is.EqualTo(BotState.Patrol), "After the contact hit the bot returns to Patrol.");
            Assert.That(hits, Is.Not.Empty, "Reaching the player should hurt them.");
            Assert.That(hits[0].amount, Is.EqualTo(bot.ContactDamage).Within(1e-4f));
            Assert.That(hits[0].botDistance, Is.LessThanOrEqualTo(bot.ContactRange + 0.5f), "Damage only happens at contact range.");
            Assert.That(integrityWhenBackToPatrol, Is.EqualTo(integrity.Max - bot.ContactDamage).Within(0.01f),
                "Integrity dropped by exactly ContactDamage.");
        }

        [UnityTest]
        public IEnumerator WallBetweenBotAndPlayer_BlocksTheChase_UntilTheWallIsRemoved()
        {
            yield return BuildScene(withWall: true);

            yield return new WaitForSeconds(3f);

            Assert.That(states, Is.Empty, "A wall blocks line of sight, so no chase starts.");
            Assert.That(bot.State, Is.EqualTo(BotState.Patrol));
            Assert.That(hits, Is.Empty);
            Assert.That(integrity.Current, Is.EqualTo(integrity.Max));

            // Control: the wall alone was what stopped the chase.
            Object.Destroy(wall);
            yield return WaitForCondition(() => states.Contains(BotState.Chase), 3f);
            Assert.That(states, Does.Contain(BotState.Chase), "With the wall gone the same bot sees and chases the player.");
        }

        [UnityTest]
        public IEnumerator PlayerBeyondSightRange_IsNotChased_UntilTheRangeGrows()
        {
            yield return BuildScene(withWall: false, sightRange: 5f);

            yield return new WaitForSeconds(3f);

            Assert.That(bot.SightRange, Is.EqualTo(5f).Within(1e-4f));
            Assert.That(states, Is.Empty, "8 m away is outside a 5 m sight range.");
            Assert.That(hits, Is.Empty);

            // Control: only the range stopped the chase.
            bot.SetSightRange(12f);
            yield return WaitForCondition(() => states.Contains(BotState.Chase), 3f);
            Assert.That(states, Does.Contain(BotState.Chase), "With a longer range the bot sees the player.");
        }

        IEnumerator BuildScene(bool withWall, float sightRange = 12f)
        {
            // NUnit reuses one fixture instance for every test in the class, so reset the recorders.
            states.Clear();
            hits.Clear();
            integrityWhenBackToPatrol = -1f;

            World = new BotTestWorld();
            if (withWall)
            {
                wall = World.AddBox("Wall", new Vector3(0f, 1.5f, 4f), new Vector3(8f, 3f, 0.5f));
            }

            World.Bake();
            BotRoute stand = World.CreateRoute(false, BotStart);
            bot = World.CreateBot(BotStart, new[] { stand });
            yield return WaitUntilReady(bot);

            bot.SetBaseSpeed(3f);
            bot.SetSightRange(sightRange);

            bot.StateChanged += OnStateChanged;
            GameEvents.PlayerDamaged += OnPlayerDamaged;
            OnTearDown(() =>
            {
                bot.StateChanged -= OnStateChanged;
                GameEvents.PlayerDamaged -= OnPlayerDamaged;
            });

            // The player appears last, so the bot is fully configured and observed before it can see anyone.
            integrity = World.CreatePlayer(PlayerStart);
            yield return null;
        }

        void OnStateChanged(BotState state)
        {
            states.Add(state);
            // The bot hurts the player first and then changes state, so integrity is already reduced here.
            if (state == BotState.Patrol && states.Contains(BotState.Chase) && integrityWhenBackToPatrol < 0f)
            {
                integrityWhenBackToPatrol = integrity.Current;
            }
        }

        void OnPlayerDamaged(float amount, Vector3 source)
        {
            hits.Add((amount, Flat(bot.transform.position, integrity.transform.position)));
        }
    }
}
