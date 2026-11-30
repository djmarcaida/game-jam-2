using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace KnownIssues.Bots.Tests
{
    /// <summary>Bad input is rejected loudly and leaves the bot unchanged; it is never silently clamped.</summary>
    public sealed class BotArgumentValidationTests : BotsPlayModeTestBase
    {
        BotController bot;

        [UnitySetUp]
        public IEnumerator BuildWorld()
        {
            World = new BotTestWorld();
            World.Bake();
            BotRoute a = World.CreateRoute(false, new Vector3(-10f, 0f, -10f), new Vector3(-10f, 0f, 0f));
            BotRoute b = World.CreateRoute(false, new Vector3(10f, 0f, -10f), new Vector3(10f, 0f, 0f));
            bot = World.CreateBot(new Vector3(-10f, 0f, -10f), new[] { a, b });
            yield return WaitUntilReady(bot);
        }

        [Test]
        public void SetBaseSpeed_RejectsNegativeNaNAndInfinity_AndKeepsTheOldSpeed()
        {
            bot.SetBaseSpeed(3f);

            Assert.That(() => bot.SetBaseSpeed(-1f), Throws.InstanceOf<ArgumentException>());
            Assert.That(() => bot.SetBaseSpeed(float.NaN), Throws.InstanceOf<ArgumentException>());
            Assert.That(() => bot.SetBaseSpeed(float.PositiveInfinity), Throws.InstanceOf<ArgumentException>());
            Assert.That(bot.BaseSpeed, Is.EqualTo(3f).Within(1e-4f));
        }

        [Test]
        public void SetBaseSpeed_AcceptsZero()
        {
            bot.SetBaseSpeed(0f);

            Assert.That(bot.BaseSpeed, Is.EqualTo(0f));
        }

        [Test]
        public void SelectRoute_RejectsOutOfRangeIndices_AndKeepsTheOldRoute()
        {
            bot.SelectRoute(1);

            Assert.That(() => bot.SelectRoute(-1), Throws.InstanceOf<ArgumentException>());
            Assert.That(() => bot.SelectRoute(2), Throws.InstanceOf<ArgumentException>());
            Assert.That(bot.RouteIndex, Is.EqualTo(1));
        }

        [Test]
        public void SetSightRange_RejectsZeroNegativeAndNaN_AndKeepsTheOldRange()
        {
            bot.SetSightRange(9f);

            Assert.That(() => bot.SetSightRange(0f), Throws.InstanceOf<ArgumentException>());
            Assert.That(() => bot.SetSightRange(-3f), Throws.InstanceOf<ArgumentException>());
            Assert.That(() => bot.SetSightRange(float.NaN), Throws.InstanceOf<ArgumentException>());
            Assert.That(bot.SightRange, Is.EqualTo(9f).Within(1e-4f));
        }

        [Test]
        public void KnobConfigure_RejectsBadArguments()
        {
            var speed = World.CreateComponent<BotSpeedKnob>("SpeedKnob");
            var route = World.CreateComponent<BotRouteKnob>("RouteKnob");

            Assert.That(() => speed.Configure(null, 1.5f, 6.5f), Throws.InstanceOf<ArgumentException>());
            Assert.That(() => route.Configure(new[] { bot }, 0), Throws.InstanceOf<ArgumentException>());
        }
    }
}
