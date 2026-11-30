using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using KnownIssues.Core;

namespace KnownIssues.Bots.Tests
{
    /// <summary>
    /// Room 3 (v1.2 Security Update) as the player meets it in the P2 sandbox. Everything is found by component
    /// type or setting label, never by GameObject name.
    /// </summary>
    public sealed class Room3IntegrationTests : BotsPlayModeTestBase
    {
        const string SandboxPath = "Assets/_Project/Scenes/Sandbox/Sandbox_P2_Bots.unity";

        [UnityTest]
        public IEnumerator Sandbox_StartsInRoomV12_WithTheThreeLyingSettingsWiredToBotKnobs()
        {
            yield return LoadSandbox();
            RoomController room = RoomController.Current;
            Assert.That(room, Is.Not.Null, "The player spawns inside Room 3.");
            Assert.That(room.Version, Is.EqualTo("v1.2"));

            SettingBinding difficulty = room.GetSetting(IndexOf(room, "Difficulty"));
            Assert.That(difficulty.Control, Is.EqualTo(SettingControl.Dropdown));
            Assert.That(difficulty.Options, Is.EqualTo(new[] { "Easy", "Normal", "Hard" }));
            Assert.That(difficulty.Target, Is.InstanceOf<BotSpeedKnob>());
            Assert.That(difficulty.ToKnobValue(0f), Is.EqualTo(1f).Within(1e-4f), "Easy is really the fastest.");
            Assert.That(difficulty.ToKnobValue(1f), Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(difficulty.ToKnobValue(2f), Is.EqualTo(0f).Within(1e-4f), "Hard is really the slowest.");

            SettingBinding language = room.GetSetting(IndexOf(room, "Language"));
            Assert.That(language.Control, Is.EqualTo(SettingControl.Dropdown));
            Assert.That(language.Options, Is.EqualTo(new[] { "English (US)", "English (UK)", "Filipino" }));
            Assert.That(language.Target, Is.InstanceOf<BotRouteKnob>());
            for (int option = 0; option < 3; option++)
            {
                Assert.That(BotRouteKnob.IndexFor(language.ToKnobValue(option), 3), Is.EqualTo(option),
                    $"Language option {option} selects route {option}.");
            }

            SettingBinding hints = room.GetSetting(IndexOf(room, "Show Hints"));
            Assert.That(hints.Control, Is.EqualTo(SettingControl.Toggle));
            Assert.That(hints.Target, Is.InstanceOf<BotSightKnob>());
        }

        [UnityTest]
        public IEnumerator FilipinoAndHard_ParkABotOnThePlate_AndTheDoorOpensWithin60Seconds()
        {
            yield return LoadSandbox();
            UseTimeScale(4f);
            RoomController room = RoomController.Current;
            Door door = Object.FindAnyObjectByType<Door>();
            PressurePlate plate = Object.FindAnyObjectByType<PressurePlate>();
            Assert.That(door, Is.Not.Null);
            Assert.That(plate, Is.Not.Null);
            Assert.That(door.IsOpen, Is.False, "Precondition: the door starts closed.");

            SelectOption(room, "Language", "Filipino");
            SelectOption(room, "Difficulty", "Hard");
            // The plate trips as soon as bot A's capsule touches it, slightly before it reaches its park point.
            yield return WaitForCondition(() => door.IsOpen && AllBots().Any(b => b.IsParked), 60f);

            Assert.That(door.IsOpen, Is.True, "Filipino + Hard opens the exit door.");
            Assert.That(plate.IsPressed, Is.True);
            Assert.That(AllBots().Any(b => b.IsParked), Is.True, "A parked bot is what holds the plate.");

            // The parked bot keeps holding the plate, so the door stays open long enough to walk through.
            yield return WaitForCondition(() => !door.IsOpen, 10f);
            Assert.That(door.IsOpen, Is.True, "The door stays open while the parked bot holds the plate.");
        }

        [UnityTest]
        public IEnumerator EnglishLanguages_NeverOpenTheDoor_AndNoBotParks([Values("English (US)", "English (UK)")] string language)
        {
            yield return LoadSandbox();
            UseTimeScale(4f);
            RoomController room = RoomController.Current;
            Door door = Object.FindAnyObjectByType<Door>();
            Assert.That(door, Is.Not.Null);

            SelectOption(room, "Language", language);
            SelectOption(room, "Difficulty", "Hard"); // the speed that opens the door under Filipino
            Assert.That(AllBots(), Is.Not.Empty);

            float end = Time.time + 45f;
            while (Time.time < end)
            {
                Assert.That(door.IsOpen, Is.False, $"The door must stay closed with Language = {language}.");
                Assert.That(AllBots().Any(b => b.IsParked), Is.False, $"No bot parks with Language = {language}.");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Player_CannotWalkOrJumpIntoTheAlcove()
        {
            yield return LoadSandbox();
            RoomController room = RoomController.Current;
            PlayerMotor motor = PlayerMotor.Active;
            PressurePlate plate = Object.FindAnyObjectByType<PressurePlate>();
            Assert.That(motor, Is.Not.Null);
            Assert.That(plate, Is.Not.Null);

            // Nothing may hit or respawn the player while we drive the controller by hand.
            foreach (BotController bot in AllBots())
            {
                bot.GetComponent<NavMeshAgent>().enabled = false;
                bot.enabled = false;
            }

            motor.enabled = false;
            var controller = motor.GetComponent<CharacterController>();
            Bounds plateBounds = plate.GetComponent<BoxCollider>().bounds;
            Vector3 respawn = room.RespawnPoint.position;
            Vector3 target = plateBounds.center;

            // (start height above the respawn floor, initial upward speed). 13.4 m/s up reaches about 4.5 m under g = 20.
            var launches = new (float height, float upSpeed)[]
            {
                (0.05f, 0f), (1.5f, 0f), (3f, 0f), (4.5f, 0f), (0.05f, 13.4f),
            };

            foreach ((float height, float upSpeed) in launches)
            {
                foreach (float xOffset in new[] { -3f, 0f, 3f })
                {
                    Vector3 start = new Vector3(respawn.x + xOffset, respawn.y + height, respawn.z);
                    DriveTowardPlate(controller, start, upSpeed, target, plateBounds);
                    Assert.That(plateBounds.Contains(controller.bounds.center), Is.False,
                        $"Player ended inside the plate trigger (start {start}, up {upSpeed}).");
                }
            }

            yield return null;
        }

        static void DriveTowardPlate(CharacterController controller, Vector3 start, float upSpeed, Vector3 target,
            Bounds plateBounds)
        {
            Transform t = controller.transform;
            controller.enabled = false;
            t.position = start;
            controller.enabled = true;
            Physics.SyncTransforms();
            Assert.That(plateBounds.Contains(controller.bounds.center), Is.False, $"Precondition: start {start} is outside the plate.");

            const float dt = 0.02f;
            float verticalSpeed = upSpeed;
            float startFlat = FlatDistance(t.position, target);
            float closestFlat = startFlat;
            for (int step = 0; step < 600; step++)
            {
                Vector3 toTarget = target - controller.bounds.center;
                toTarget.y = 0f;
                Vector3 horizontal = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized * 5f : Vector3.zero;
                if (controller.isGrounded && verticalSpeed < 0f)
                {
                    verticalSpeed = -2f;
                }

                verticalSpeed += -20f * dt;
                controller.Move((horizontal + Vector3.up * verticalSpeed) * dt);

                Assert.That(plateBounds.Contains(controller.bounds.center), Is.False,
                    $"Player entered the plate trigger at step {step} (start {start}, up {upSpeed}).");
                Assert.That(plateBounds.Contains(t.position), Is.False, $"Player's feet entered the plate trigger at step {step}.");
                closestFlat = Mathf.Min(closestFlat, FlatDistance(t.position, target));
            }

            Assert.That(startFlat - closestFlat, Is.GreaterThan(1f),
                $"Sanity: the driven player should have moved toward the plate (start {start}).");
        }

        static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        static BotController[] AllBots() => Object.FindObjectsByType<BotController>(FindObjectsSortMode.None);

        static IEnumerator LoadSandbox()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                SandboxPath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Ignore("Sandbox tests run in the editor only.");
            yield break;
#endif
            // Let Awake/Start run and give physics a few steps to report the room trigger.
            for (int i = 0; i < 5; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            yield return WaitForCondition(() => RoomController.Current != null, 2f);
        }

        static int IndexOf(RoomController room, string label)
        {
            for (int i = 0; i < room.SettingCount; i++)
            {
                if (room.GetSetting(i).Label == label)
                {
                    return i;
                }
            }

            Assert.Fail($"Room {room.name} has no setting labelled '{label}'.");
            return -1;
        }

        static void SelectOption(RoomController room, string label, string option)
        {
            int index = IndexOf(room, label);
            int optionIndex = room.GetSetting(index).Options.ToList().IndexOf(option);
            Assert.That(optionIndex, Is.GreaterThanOrEqualTo(0), $"Setting '{label}' has no option '{option}'.");
            room.ChangeSetting(index, optionIndex);
        }
    }
}
