using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace KnownIssues.Bots.Tests
{
    /// <summary>Route selection (the Language knob), looping patrols and parking.</summary>
    public sealed class BotRouteTests : BotsPlayModeTestBase
    {
        const float VisitRadius = 0.8f;

        static readonly Vector3[] WestLoop = { new Vector3(-20f, 0f, -20f), new Vector3(-20f, 0f, -8f) };
        static readonly Vector3[] EastLoop = { new Vector3(20f, 0f, -20f), new Vector3(20f, 0f, -8f), new Vector3(10f, 0f, -14f) };
        static readonly Vector3[] ParkPoints = { new Vector3(-10f, 0f, 5f), new Vector3(10f, 0f, 20f) };

        BotRoute west;
        BotRoute east;
        BotRoute park;

        [UnitySetUp]
        public IEnumerator BuildWorld()
        {
            World = new BotTestWorld();
            World.Bake();
            west = World.CreateRoute(false, WestLoop);
            east = World.CreateRoute(false, EastLoop);
            park = World.CreateRoute(true, ParkPoints);
            yield break;
        }

        [TestCase(0f, 3, 0)]
        [TestCase(0.5f, 3, 1)]
        [TestCase(1f, 3, 2)]
        [TestCase(0.74f, 3, 1)]
        [TestCase(0.76f, 3, 2)]
        [TestCase(0f, 1, 0)]
        [TestCase(1f, 1, 0)]
        [TestCase(0f, 2, 0)]
        [TestCase(1f, 2, 1)]
        public void IndexFor_MapsTheKnobValueToARouteIndex(float value, int routeCount, int expected)
        {
            Assert.That(BotRouteKnob.IndexFor(value, routeCount), Is.EqualTo(expected));
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void IndexFor_RejectsAnInvalidRouteCount(int routeCount)
        {
            Assert.That(() => BotRouteKnob.IndexFor(0.5f, routeCount), Throws.InstanceOf<ArgumentException>());
        }

        [Test]
        public void BotRoute_ReportsItsWaypoints()
        {
            Assert.That(west.Count, Is.EqualTo(2));
            Assert.That(west.ParksAtEnd, Is.False);
            Assert.That(park.ParksAtEnd, Is.True);
            Assert.That(Vector3.Distance(west.GetPoint(1), WestLoop[1]), Is.LessThan(1e-3f));
            Assert.That(east.NearestIndex(new Vector3(19f, 0f, -9f)), Is.EqualTo(1));
            Assert.That(() => west.GetPoint(2), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => west.GetPoint(-1), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void BotRoute_ConfigureRejectsEmptyListsAndNullWaypoints()
        {
            BotRoute route = World.CreateComponent<BotRoute>("BadRoute");

            Assert.That(() => route.Configure(new Transform[0], false), Throws.InstanceOf<ArgumentException>());
            Assert.That(() => route.Configure(new Transform[] { null }, false), Throws.InstanceOf<ArgumentException>());
        }

        [UnityTest]
        public IEnumerator NonParkRoute_LoopsBackToTheFirstWaypoint()
        {
            UseTimeScale(2f);
            BotController bot = World.CreateBot(EastLoop[0], new[] { east });
            yield return WaitUntilReady(bot);
            bot.SetBaseSpeed(6f);

            // Count separate arrivals at waypoint 0. The first is the start; a second proves last -> first.
            int arrivals = 0;
            bool wasNear = false;
            bool visitedOthers = false;
            float end = Time.time + 40f;
            while (arrivals < 2 && Time.time < end)
            {
                bool near = Flat(bot.transform.position, EastLoop[0]) <= VisitRadius;
                if (near && !wasNear)
                {
                    arrivals++;
                }

                wasNear = near;
                visitedOthers |= Flat(bot.transform.position, EastLoop[1]) <= VisitRadius
                                 || Flat(bot.transform.position, EastLoop[2]) <= VisitRadius;
                yield return null;
            }

            Assert.That(visitedOthers, Is.True, "The bot walks the other waypoints before looping.");
            Assert.That(arrivals, Is.GreaterThanOrEqualTo(2), "A non-park route loops from the last waypoint back to the first.");
            Assert.That(bot.IsParked, Is.False);
        }

        [UnityTest]
        public IEnumerator SwitchingRoute_MakesTheBotFollowTheNewRoutesWaypoints()
        {
            UseTimeScale(2f);
            BotController bot = World.CreateBot(WestLoop[0], new[] { west, east });
            yield return WaitUntilReady(bot);
            bot.SetBaseSpeed(6f);

            var westVisited = new bool[WestLoop.Length];
            yield return TrackVisits(bot, WestLoop, westVisited, VisitRadius, 20f);
            Assert.That(westVisited, Is.All.True, "Precondition: the bot patrols its first route.");
            Assert.That(bot.RouteIndex, Is.EqualTo(0));

            bot.SelectRoute(1);
            Assert.That(bot.RouteIndex, Is.EqualTo(1));

            var eastVisited = new bool[EastLoop.Length];
            yield return TrackVisits(bot, EastLoop, eastVisited, VisitRadius, 40f);
            Assert.That(eastVisited, Is.All.True, "After switching, the bot reaches every waypoint of the new route.");
            Assert.That(bot.IsParked, Is.False);
        }

        [UnityTest]
        public IEnumerator SelectRoute_BeforeStart_TakesEffectOnceTheBotWakesUp()
        {
            UseTimeScale(2f);
            BotController bot = World.CreateBot(WestLoop[0], new[] { west, east });
            bot.SelectRoute(1); // same frame as creation, before Start has run
            yield return WaitUntilReady(bot);
            bot.SetBaseSpeed(6f);

            Assert.That(bot.RouteIndex, Is.EqualTo(1));
            var eastVisited = new bool[EastLoop.Length];
            yield return TrackVisits(bot, EastLoop, eastVisited, VisitRadius, 40f);
            Assert.That(eastVisited, Is.All.True);
        }

        [UnityTest]
        public IEnumerator RouteKnob_SelectsTheMappedRouteOnEveryBot()
        {
            BotController botA = World.CreateBot(WestLoop[0], new[] { west, east, park });
            BotController botB = World.CreateBot(EastLoop[0], new[] { west, east, park });
            var knob = World.CreateComponent<BotRouteKnob>("RouteKnob");
            knob.Configure(new[] { botA, botB }, 3);
            yield return WaitUntilReady(botA, botB);

            knob.Set(0.5f);
            yield return null;
            Assert.That(botA.RouteIndex, Is.EqualTo(1));
            Assert.That(botB.RouteIndex, Is.EqualTo(1));

            knob.SetQuietly(1f);
            yield return null;
            Assert.That(botA.RouteIndex, Is.EqualTo(2));
            Assert.That(botB.RouteIndex, Is.EqualTo(2));

            knob.Set(0f);
            yield return null;
            Assert.That(botA.RouteIndex, Is.EqualTo(0));
            Assert.That(botB.RouteIndex, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator ParkRoute_StopsTheBotAtThePark_AndSwitchingAwayLetsItLeave()
        {
            UseTimeScale(3f);
            BotController bot = World.CreateBot(WestLoop[0], new[] { west, park });
            yield return WaitUntilReady(bot);
            bot.SetBaseSpeed(6f);
            Vector3 parkPoint = ParkPoints[ParkPoints.Length - 1];

            bot.SelectRoute(1);
            yield return WaitForCondition(() => bot.IsParked, 40f);

            Assert.That(bot.IsParked, Is.True, "The bot should park at the end of a park route.");
            Assert.That(Flat(bot.transform.position, parkPoint), Is.LessThan(0.6f), "It parks on the park point.");

            // Stays put: position stable and still parked for a few seconds of game time.
            Vector3 parkedAt = bot.transform.position;
            float end = Time.time + 4f;
            while (Time.time < end)
            {
                Assert.That(bot.IsParked, Is.True, "A parked bot stays parked.");
                Assert.That(Vector3.Distance(bot.transform.position, parkedAt), Is.LessThan(0.1f), "A parked bot does not drift.");
                yield return null;
            }

            bot.SelectRoute(0);
            yield return null;
            Assert.That(bot.IsParked, Is.False, "Switching routes unparks the bot.");

            yield return WaitForCondition(() => Flat(bot.transform.position, parkPoint) > 4f, 15f);
            Assert.That(Flat(bot.transform.position, parkPoint), Is.GreaterThan(4f), "The unparked bot leaves the park point.");
            Assert.That(bot.IsParked, Is.False);
        }
    }
}
