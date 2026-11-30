using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace KnownIssues.Core.Tests
{
    /// <summary>
    /// The path every teammate takes first: open a sandbox, press Play, open Settings, change things.
    /// Unexpected errors or exceptions in the log fail these tests.
    /// </summary>
    public sealed class SandboxSmokeTests
    {
        const string SandboxPath = "Assets/_Project/Scenes/Sandbox/Sandbox_P1_Core.unity";

        [UnityTest]
        public IEnumerator Sandbox_PlayerStartsInsideTheRoom()
        {
            yield return LoadSandbox();

            Assert.That(PlayerMotor.Active, Is.Not.Null, "The sandbox should contain the Player prefab.");
            Assert.That(RoomController.Current, Is.Not.Null, "The player spawns inside the room, so it should be the current room.");
            Assert.That(RoomController.Current.Version, Is.EqualTo("v1.0"));
        }

        [UnityTest]
        public IEnumerator SettingsMenu_ListsTheRoomSettingsAndDrivesTheirKnobs()
        {
            yield return LoadSandbox();
            SettingsMenu menu = Object.FindAnyObjectByType<SettingsMenu>();
            RoomController room = RoomController.Current;
            Assert.That(menu, Is.Not.Null);
            Assert.That(room, Is.Not.Null);

            menu.Open();
            yield return null;

            Assert.That(menu.IsOpen, Is.True);
            Assert.That(menu.GetComponentsInChildren<Slider>().Length, Is.EqualTo(2), "Brightness and Jump Height");
            Assert.That(menu.GetComponentsInChildren<Toggle>().Length, Is.EqualTo(0), "Room 1 has no toggles");

            int brightnessIndex = IndexOf(room, "Brightness");
            int jumpIndex = IndexOf(room, "Jump Height");
            room.ChangeSetting(brightnessIndex, 1f);
            room.ChangeSetting(jumpIndex, 1f);

            Assert.That(room.GetSetting(brightnessIndex).Target.Value, Is.EqualTo(1f));
            Assert.That(PlayerMotor.Active.JumpHeight, Is.EqualTo(2.4f).Within(1e-4f));
            Assert.That(room.GetSettingValue(jumpIndex), Is.EqualTo(1f));

            menu.Close();
            Assert.That(menu.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator EventSystem_NavigatesWithArrowKeysOnlyAndExcludesWasdAndSpace()
        {
            yield return LoadSandbox();
            EventSystem eventSystem = EventSystem.current;
            Assert.That(eventSystem, Is.Not.Null);

            var uiModule = eventSystem.GetComponent<InputSystemUIInputModule>();
            var configurator = eventSystem.GetComponent<CoreUIInputConfigurator>();
            Assert.That(uiModule, Is.Not.Null);
            Assert.That(configurator, Is.Not.Null);
            Assert.That(configurator.ActiveActionsAsset, Is.Not.Null);

            var navigate = configurator.ActiveActionsAsset.FindAction("UI/Navigate", true);
            string[] navPaths = navigate.bindings.Select(b => b.effectivePath).ToArray();
            Assert.That(navPaths, Does.Contain("<Keyboard>/upArrow"));
            Assert.That(navPaths, Does.Contain("<Keyboard>/downArrow"));
            Assert.That(navPaths, Does.Not.Contain("<Keyboard>/w"));
            Assert.That(navPaths, Does.Not.Contain("<Keyboard>/s"));
            Assert.That(navPaths, Does.Not.Contain("<Keyboard>/a"));
            Assert.That(navPaths, Does.Not.Contain("<Keyboard>/d"));
            Assert.That(navPaths, Does.Not.Contain("<Gamepad>/leftStick"));

            var submit = configurator.ActiveActionsAsset.FindAction("UI/Submit", true);
            string[] submitPaths = submit.bindings.Select(b => b.effectivePath).ToArray();
            Assert.That(submitPaths, Does.Contain("<Keyboard>/enter"));
            Assert.That(submitPaths, Does.Not.Contain("<Keyboard>/space"));
        }

        [UnityTest]
        public IEnumerator Damage_ToZeroRespawnsThePlayerAtTheRoomRespawnPoint()
        {
            yield return LoadSandbox();
            PlayerIntegrity integrity = PlayerMotor.Active.GetComponent<PlayerIntegrity>();
            PlayerMotor.Active.Teleport(new Vector3(3f, 0.05f, 5f), Quaternion.identity);
            yield return null;

            integrity.Damage(integrity.Max + 1f, Vector3.zero);
            yield return null;

            Vector3 expected = RoomController.Current.RespawnPoint.position;
            Assert.That(Vector3.Distance(PlayerMotor.Active.transform.position, expected), Is.LessThan(0.5f));
            Assert.That(integrity.Current, Is.EqualTo(integrity.Max));
        }

        static IEnumerator LoadSandbox()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                SandboxPath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Ignore("Sandbox smoke tests run in the editor only.");
            yield break;
#endif
            // Let Awake/Start run and give physics a few steps to report the room trigger.
            for (int i = 0; i < 5; i++)
            {
                yield return new WaitForFixedUpdate();
            }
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
    }
}
