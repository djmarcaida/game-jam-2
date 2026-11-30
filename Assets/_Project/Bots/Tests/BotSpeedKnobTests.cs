using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using KnownIssues.Core;

namespace KnownIssues.Bots.Tests
{
    /// <summary>The Difficulty knob (and the Show Hints knob) drive every bot's real speed and sight.</summary>
    public sealed class BotSpeedKnobTests : BotsPlayModeTestBase
    {
        static readonly Vector3[] LongRunWest = { new Vector3(-30f, 0f, -20f), new Vector3(30f, 0f, -20f) };
        static readonly Vector3[] LongRunEast = { new Vector3(-30f, 0f, 20f), new Vector3(30f, 0f, 20f) };

        BotController botA;
        BotController botB;
        BotSpeedKnob knob;
        readonly List<(SettingKnob knob, float value)> applied = new List<(SettingKnob, float)>();

        [UnitySetUp]
        public IEnumerator BuildWorld()
        {
            applied.Clear(); // NUnit reuses one fixture instance for every test in the class
            World = new BotTestWorld();
            World.Bake();
            botA = World.CreateBot(LongRunWest[0], new[] { World.CreateRoute(false, LongRunWest) }, withFootsteps: true);
            botB = World.CreateBot(LongRunEast[0], new[] { World.CreateRoute(false, LongRunEast) }, withFootsteps: true);
            knob = World.CreateComponent<BotSpeedKnob>("SpeedKnob");
            knob.Configure(new[] { botA, botB }, 1.5f, 6.5f);

            void Record(SettingKnob k, float v) => applied.Add((k, v));
            GameEvents.SettingApplied += Record;
            OnTearDown(() => GameEvents.SettingApplied -= Record);

            yield return WaitUntilReady(botA, botB);
        }

        [TestCase(0f, 1.5f)]
        [TestCase(0.5f, 4f)]
        [TestCase(1f, 6.5f)]
        public void SpeedFor_MapsTheKnobLinearlyToSpeed(float value, float expected)
        {
            Assert.That(knob.SpeedFor(value), Is.EqualTo(expected).Within(1e-4f));
        }

        [UnityTest]
        public IEnumerator Set_GivesEveryBotTheMappedSpeed_AndRaisesSettingApplied(
            [ValueSource(nameof(KnobValues))] float value)
        {
            // Start from a speed no knob value maps to, so the 0.5 case cannot pass on the 4 m/s default.
            botA.SetBaseSpeed(0.25f);
            botB.SetBaseSpeed(0.25f);
            knob.Set(value);
            yield return null;
            yield return null;

            float expected = knob.SpeedFor(value);
            Assert.That(botA.BaseSpeed, Is.EqualTo(expected).Within(1e-4f));
            Assert.That(botB.BaseSpeed, Is.EqualTo(expected).Within(1e-4f));
            Assert.That(botA.GetComponent<NavMeshAgent>().speed, Is.EqualTo(expected).Within(1e-4f), "The agent follows BaseSpeed.");
            Assert.That(botB.GetComponent<NavMeshAgent>().speed, Is.EqualTo(expected).Within(1e-4f));
            Assert.That(applied, Has.Count.EqualTo(1));
            Assert.That(applied[0].knob, Is.SameAs(knob));
            Assert.That(applied[0].value, Is.EqualTo(value).Within(1e-5f));
        }

        [UnityTest]
        public IEnumerator SetQuietly_GivesEveryBotTheMappedSpeed_WithoutRaisingSettingApplied(
            [ValueSource(nameof(KnobValues))] float value)
        {
            // Start from a speed no knob value maps to, so the 0.5 case cannot pass on the 4 m/s default.
            botA.SetBaseSpeed(0.25f);
            botB.SetBaseSpeed(0.25f);
            knob.SetQuietly(value);
            yield return null;
            yield return null;

            float expected = knob.SpeedFor(value);
            Assert.That(botA.BaseSpeed, Is.EqualTo(expected).Within(1e-4f));
            Assert.That(botB.BaseSpeed, Is.EqualTo(expected).Within(1e-4f));
            Assert.That(botA.GetComponent<NavMeshAgent>().speed, Is.EqualTo(expected).Within(1e-4f));
            Assert.That(applied, Is.Empty);
        }

        [UnityTest]
        public IEnumerator Set_RaisesReconfiguredOnEveryBot()
        {
            int reconfiguredA = 0;
            int reconfiguredB = 0;
            void CountA() => reconfiguredA++;
            void CountB() => reconfiguredB++;
            botA.Reconfigured += CountA;
            botB.Reconfigured += CountB;
            OnTearDown(() => { botA.Reconfigured -= CountA; botB.Reconfigured -= CountB; });

            knob.Set(1f);
            yield return null;

            Assert.That(reconfiguredA, Is.GreaterThanOrEqualTo(1));
            Assert.That(reconfiguredB, Is.GreaterThanOrEqualTo(1));
        }

        [UnityTest]
        public IEnumerator FootstepPitch_IsHigherWhenTheBotWalksFast()
        {
            UseTimeScale(2f);
            botA.SetBaseSpeed(6.5f);
            botB.SetBaseSpeed(1.5f);

            // Wait until both bots have reached their (different) cruising speeds.
            NavMeshAgent fastAgent = botA.GetComponent<NavMeshAgent>();
            NavMeshAgent slowAgent = botB.GetComponent<NavMeshAgent>();
            yield return WaitForCondition(() => fastAgent.velocity.magnitude > 6f && slowAgent.velocity.magnitude > 1.3f, 8f);
            yield return null;

            float fastSpeed = fastAgent.velocity.magnitude;
            float slowSpeed = slowAgent.velocity.magnitude;
            Assert.That(fastSpeed, Is.GreaterThan(slowSpeed + 3f), "Precondition: one bot really walks faster.");
            Assert.That(botA.Footsteps.pitch, Is.GreaterThan(botB.Footsteps.pitch + 0.2f));
            Assert.That(botA.Footsteps.pitch, Is.EqualTo(PitchFor(fastSpeed)).Within(0.1f));
            Assert.That(botB.Footsteps.pitch, Is.EqualTo(PitchFor(slowSpeed)).Within(0.1f));
        }

        [UnityTest]
        public IEnumerator SightKnob_MapsValueToEveryBotsSightRange()
        {
            BotSightKnob sight = World.CreateComponent<BotSightKnob>("SightKnob");
            sight.Configure(new[] { botA, botB }, 7f, 12f);
            Assert.That(sight.RangeFor(0f), Is.EqualTo(7f).Within(1e-4f));
            Assert.That(sight.RangeFor(1f), Is.EqualTo(12f).Within(1e-4f));

            sight.Set(0f);
            yield return null;
            Assert.That(botA.SightRange, Is.EqualTo(7f).Within(1e-4f));
            Assert.That(botB.SightRange, Is.EqualTo(7f).Within(1e-4f));

            sight.SetQuietly(1f);
            yield return null;
            Assert.That(botA.SightRange, Is.EqualTo(12f).Within(1e-4f));
            Assert.That(botB.SightRange, Is.EqualTo(12f).Within(1e-4f));
        }

        static IEnumerable<float> KnobValues() => new[] { 0f, 0.5f, 1f };

        // Mirrors the spec: pitch = Lerp(0.8, 1.6, InverseLerp(0, 6 m/s, speed)).
        static float PitchFor(float metersPerSecond) => Mathf.Lerp(0.8f, 1.6f, Mathf.InverseLerp(0f, 6f, metersPerSecond));
    }
}
