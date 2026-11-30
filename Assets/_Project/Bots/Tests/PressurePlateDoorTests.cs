using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace KnownIssues.Bots.Tests
{
    /// <summary>
    /// Bots (and the player) standing on a plate hold the door open. Doors built at runtime have no
    /// AnimatorController, so these tests read <see cref="Door.IsOpen"/> and <see cref="Door.OpenChanged"/>.
    /// </summary>
    public sealed class PressurePlateDoorTests : BotsPlayModeTestBase
    {
        static readonly Vector3 PlateCenter = new Vector3(10f, 0f, 10f);
        static readonly Vector3 PlateSize = new Vector3(4f, 2f, 4f);
        static readonly Vector3 AwayStart = new Vector3(-20f, 0f, -20f);
        static readonly Vector3[] AwayLoop = { new Vector3(-20f, 0f, -20f), new Vector3(-20f, 0f, -10f) };

        BotRoute awayRoute;
        PressurePlate plate;
        Door door;
        readonly List<bool> doorEvents = new List<bool>();
        readonly List<bool> plateEvents = new List<bool>();

        [UnitySetUp]
        public IEnumerator BuildWorld()
        {
            // NUnit reuses one fixture instance for every test in the class, so reset the recorders.
            doorEvents.Clear();
            plateEvents.Clear();
            UseTimeScale(3f);
            World = new BotTestWorld();
            World.Bake();
            awayRoute = World.CreateRoute(false, AwayLoop);
            yield break;
        }

        [UnityTest]
        public IEnumerator BotParkedOnThePlate_PressesItAndOpensTheDoor_AndLeavingClosesIt()
        {
            BuildPlateAndDoor(required: 1);
            BotRoute parkOnPlate = World.CreateRoute(true, new Vector3(-10f, 0f, 0f), PlateCenter);
            BotController bot = World.CreateBot(AwayStart, new[] { awayRoute, parkOnPlate });
            yield return WaitUntilReady(bot);
            bot.SetBaseSpeed(6f);
            Assert.That(plate.IsPressed, Is.False, "Precondition: nobody is on the plate.");
            Assert.That(door.IsOpen, Is.False, "Precondition: the door starts closed.");

            bot.SelectRoute(1);
            // The plate trips as soon as the bot's capsule touches it, slightly before the bot reaches its park point.
            yield return WaitForCondition(() => door.IsOpen && bot.IsParked, 40f);

            Assert.That(bot.IsParked, Is.True);
            Assert.That(plate.Count, Is.EqualTo(1));
            Assert.That(plate.IsPressed, Is.True);
            Assert.That(door.IsOpen, Is.True);

            bot.SelectRoute(0);
            yield return WaitForCondition(() => !door.IsOpen, 20f);

            Assert.That(plate.Count, Is.EqualTo(0));
            Assert.That(plate.IsPressed, Is.False);
            Assert.That(door.IsOpen, Is.False, "The door closes once the bot leaves.");
            Assert.That(plateEvents, Is.EqualTo(new[] { true, false }));
            Assert.That(doorEvents, Is.EqualTo(new[] { true, false }));
        }

        [UnityTest]
        public IEnumerator PlayerStandingOnThePlate_AlsoOpensTheDoor_AndStepOffCloses()
        {
            BuildPlateAndDoor(required: 1);
            var integrity = World.CreatePlayer(new Vector3(PlateCenter.x, 0.05f, PlateCenter.z));
            var motor = integrity.GetComponent<KnownIssues.Core.PlayerMotor>();

            yield return WaitForCondition(() => door.IsOpen, 5f);
            Assert.That(plate.Count, Is.EqualTo(1));
            Assert.That(plate.IsPressed, Is.True);
            Assert.That(door.IsOpen, Is.True, "The player's weight counts.");

            motor.Teleport(new Vector3(-20f, 0.05f, 20f), Quaternion.identity);
            yield return WaitForCondition(() => !door.IsOpen, 5f);

            Assert.That(plate.IsPressed, Is.False);
            Assert.That(door.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator PlateThatIgnoresThePlayer_StaysUnpressedUnderThePlayer()
        {
            BuildPlateAndDoor(required: 1, countPlayer: false);
            World.CreatePlayer(new Vector3(PlateCenter.x, 0.05f, PlateCenter.z));

            yield return new WaitForSeconds(1f);

            Assert.That(plate.Count, Is.EqualTo(0));
            Assert.That(plate.IsPressed, Is.False);
            Assert.That(door.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator DestroyedBot_DropsOutOfThePlateCount_AndTheDoorCloses()
        {
            BuildPlateAndDoor(required: 1);
            BotController bot = ParkBotOnPlate();
            yield return WaitUntilReady(bot);
            bot.SetBaseSpeed(6f);
            bot.SelectRoute(1);
            yield return WaitForCondition(() => door.IsOpen, 40f);
            Assert.That(plate.IsPressed, Is.True, "Precondition: the bot holds the plate.");

            Object.Destroy(bot.gameObject);
            yield return WaitForCondition(() => !door.IsOpen, 5f);

            Assert.That(plate.Count, Is.EqualTo(0));
            Assert.That(plate.IsPressed, Is.False);
            Assert.That(door.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator DisabledBot_DropsOutOfThePlateCount_AndTheDoorCloses()
        {
            BuildPlateAndDoor(required: 1);
            BotController bot = ParkBotOnPlate();
            yield return WaitUntilReady(bot);
            bot.SetBaseSpeed(6f);
            bot.SelectRoute(1);
            yield return WaitForCondition(() => door.IsOpen, 40f);
            Assert.That(plate.IsPressed, Is.True, "Precondition: the bot holds the plate.");

            bot.gameObject.SetActive(false);
            yield return WaitForCondition(() => !door.IsOpen, 5f);

            Assert.That(plate.Count, Is.EqualTo(0));
            Assert.That(door.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator PlateWithRequiredCountTwo_NeedsTwoDistinctBots()
        {
            BuildPlateAndDoor(required: 2);
            BotRoute parkLeft = World.CreateRoute(true, new Vector3(-10f, 0f, 0f), PlateCenter + new Vector3(-1.2f, 0f, 0f));
            BotRoute parkRight = World.CreateRoute(true, new Vector3(-10f, 0f, 2f), PlateCenter + new Vector3(1.2f, 0f, 0f));
            BotController botA = World.CreateBot(AwayStart, new[] { awayRoute, parkLeft });
            BotController botB = World.CreateBot(AwayStart + new Vector3(-3f, 0f, 0f), new[] { awayRoute, parkRight });
            yield return WaitUntilReady(botA, botB);
            botA.SetBaseSpeed(6f);
            botB.SetBaseSpeed(6f);
            Assert.That(plate.RequiredCount, Is.EqualTo(2));

            botA.SelectRoute(1);
            yield return WaitForCondition(() => botA.IsParked, 40f);
            yield return new WaitForSeconds(1f);
            Assert.That(botA.IsParked, Is.True, "Precondition: the first bot holds the plate.");
            Assert.That(plate.Count, Is.EqualTo(1), "One bot is not enough.");
            Assert.That(plate.IsPressed, Is.False);
            Assert.That(door.IsOpen, Is.False);

            botB.SelectRoute(1);
            yield return WaitForCondition(() => door.IsOpen, 40f);

            Assert.That(plate.Count, Is.EqualTo(2));
            Assert.That(plate.IsPressed, Is.True);
            Assert.That(door.IsOpen, Is.True);
        }

        [UnityTest]
        public IEnumerator DoorSetOpen_RaisesOpenChangedForEachChange()
        {
            BuildPlateAndDoor(required: 1);
            yield return null;

            door.SetOpen(true);
            Assert.That(door.IsOpen, Is.True);
            door.SetOpen(false);
            Assert.That(door.IsOpen, Is.False);

            Assert.That(doorEvents, Is.EqualTo(new[] { true, false }));
        }

        BotController ParkBotOnPlate()
        {
            BotRoute parkOnPlate = World.CreateRoute(true, new Vector3(-10f, 0f, 0f), PlateCenter);
            return World.CreateBot(AwayStart, new[] { awayRoute, parkOnPlate });
        }

        void BuildPlateAndDoor(int required, bool countPlayer = true)
        {
            plate = World.CreatePlate(PlateCenter, PlateSize, required, countBots: true, countPlayer: countPlayer);
            door = World.CreateDoor(plate);
            plate.PressedChanged += plateEvents.Add;
            door.OpenChanged += doorEvents.Add;
            OnTearDown(() =>
            {
                plate.PressedChanged -= plateEvents.Add;
                door.OpenChanged -= doorEvents.Add;
            });
        }
    }
}
