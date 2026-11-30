using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace KnownIssues.Core.Tests
{
    public sealed class SettingsMenuTests
    {
        readonly List<GameObject> spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            // Isolate from any scene objects left loaded by prior PlayMode test fixtures.
            foreach (RoomController existing in UnityEngine.Object.FindObjectsByType<RoomController>(FindObjectsSortMode.None))
            {
                existing.gameObject.SetActive(false);
            }

            foreach (SettingsMenu existing in UnityEngine.Object.FindObjectsByType<SettingsMenu>(FindObjectsSortMode.None))
            {
                existing.gameObject.SetActive(false);
            }
        }

        [TearDown]
        public void TearDown()
        {
            PauseService.SetPaused(false);
            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                if (spawned[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(spawned[i]);
                }
            }

            spawned.Clear();
        }

        [UnityTest]
        public IEnumerator InvertedToggles_DisplaysOppositeStateWithoutCorruptingKnobValue()
        {
            EnsureEventSystem();
            RecordingKnob toggleKnob = CreateKnob("ToggleKnob");
            RoomController room = CreateRoom(
                "Room_InvertedToggle",
                ConventionBreak.InvertedToggles,
                new[] { SettingBinding.Toggle("Door Lock", toggleKnob, false) },
                showReset: false,
                resetKnob: null);

            SettingsMenu menu = CreateMenu(startUnlocked: true);
            yield return null;

            room.Enter();
            menu.Open();
            yield return null;

            Toggle uiToggle = menu.GetComponentInChildren<Toggle>();
            Assert.That(uiToggle, Is.Not.Null);
            // Actual raw default is 0 (false), so InvertedToggles displays ON (true).
            Assert.That(uiToggle.isOn, Is.True);
            Assert.That(room.GetSettingValue(0), Is.EqualTo(0f));

            // User clicks toggle off in UI -> actual value becomes 1 (true) while UI shows OFF.
            uiToggle.isOn = false;
            yield return null;

            Assert.That(room.GetSettingValue(0), Is.EqualTo(1f));
            Assert.That(toggleKnob.Value, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator InvertedMenuNavigation_SwapsUpAndDownExplicitNavigation()
        {
            EnsureEventSystem();
            RecordingKnob k0 = CreateKnob("Knob0");
            RecordingKnob k1 = CreateKnob("Knob1");
            RecordingKnob k2 = CreateKnob("Knob2");

            RoomController room = CreateRoom(
                "Room_InvertedNav",
                ConventionBreak.InvertedMenuNavigation,
                new[]
                {
                    SettingBinding.Slider("First", k0, 0.2f),
                    SettingBinding.Slider("Second", k1, 0.5f),
                    SettingBinding.Slider("Third", k2, 0.8f),
                },
                showReset: false,
                resetKnob: null);

            SettingsMenu menu = CreateMenu(startUnlocked: true);
            yield return null;

            room.Enter();
            menu.Open();
            yield return null;

            Slider[] sliders = menu.GetComponentsInChildren<Slider>();
            Assert.That(sliders.Length, Is.EqualTo(3));

            // In inverted navigation, Up on row 0 goes down to row 1, and Down on row 0 wraps up to row 2.
            Assert.That(sliders[0].navigation.mode, Is.EqualTo(Navigation.Mode.Explicit));
            Assert.That(sliders[0].FindSelectableOnUp(), Is.SameAs(sliders[1]));
            Assert.That(sliders[0].FindSelectableOnDown(), Is.SameAs(sliders[2]));
            Assert.That(sliders[1].FindSelectableOnUp(), Is.SameAs(sliders[2]));
            Assert.That(sliders[1].FindSelectableOnDown(), Is.SameAs(sliders[0]));
        }

        [UnityTest]
        public IEnumerator Room5ResetToDefault_ConfirmDialogOpensDoorAndRaisesSettingApplied()
        {
            EnsureEventSystem();
            RecordingKnob decoyKnob = CreateKnob("DecoyKnob");
            RecordingKnob doorKnob = CreateKnob("DoorKnob");

            RoomController room = CreateRoom(
                "Room_v2_Test",
                ConventionBreak.InvertedToggles | ConventionBreak.InvertedMenuNavigation,
                new[] { SettingBinding.Slider("Decoy", decoyKnob, 0.3f) },
                showReset: true,
                resetKnob: doorKnob);

            SettingsMenu menu = CreateMenu(startUnlocked: true);
            yield return null;

            room.Enter();
            room.ChangeSetting(0, 0.9f);
            menu.Open();
            yield return null;

            menu.OpenConfirmResetDialog();
            yield return null;

            Assert.That(menu.IsConfirmDialogOpen, Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.Not.Null);
            Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("KeepProgressButton"));

            // Canceling keeps progress and does not trigger the door knob.
            menu.CancelReset();
            yield return null;
            Assert.That(menu.IsConfirmDialogOpen, Is.False);
            Assert.That(doorKnob.ChangeCount, Is.EqualTo(0));
            Assert.That(room.GetSettingValue(0), Is.EqualTo(0.9f).Within(1e-4f));

            // Confirming Reset restores default AND triggers the door knob with SettingApplied feedback.
            int doorAppliedCount = 0;
            Action<SettingKnob, float> handler = (knob, value) =>
            {
                if (knob == doorKnob && Mathf.Approximately(value, 1f))
                {
                    doorAppliedCount++;
                }
            };

            GameEvents.SettingApplied += handler;
            try
            {
                menu.OpenConfirmResetDialog();
                menu.ConfirmReset();
                yield return null;
            }
            finally
            {
                GameEvents.SettingApplied -= handler;
            }

            Assert.That(menu.IsConfirmDialogOpen, Is.False);
            Assert.That(room.GetSettingValue(0), Is.EqualTo(0.3f).Within(1e-4f));
            Assert.That(doorKnob.Value, Is.EqualTo(1f));
            Assert.That(doorAppliedCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RealPause_ClosesOpenSettingsMenu()
        {
            EnsureEventSystem();
            RecordingKnob knob = CreateKnob("Knob");
            RoomController room = CreateRoom(
                "Room_PauseTest",
                ConventionBreak.None,
                new[] { SettingBinding.Slider("Brightness", knob, 0.5f) },
                showReset: false,
                resetKnob: null);

            SettingsMenu menu = CreateMenu(startUnlocked: true);
            yield return null;

            room.Enter();
            menu.Open();
            Assert.That(menu.IsOpen, Is.True);

            PauseService.SetPaused(true);
            yield return null;

            Assert.That(menu.IsOpen, Is.False);
            PauseService.SetPaused(false);
        }

        [UnityTest]
        public IEnumerator Dropdown_SizesItemsForReadabilityAndCollapsesOnMenuClose()
        {
            EnsureEventSystem();
            RecordingKnob difficultyKnob = CreateKnob("DifficultyKnob");
            RecordingKnob languageKnob = CreateKnob("LanguageKnob");

            RoomController room = CreateRoom(
                "Room_DropdownTest",
                ConventionBreak.None,
                new[]
                {
                    SettingBinding.Dropdown("Difficulty", difficultyKnob, new[] { "Easy", "Normal", "Hard" }, new[] { 1f, 0.5f, 0f }, 1),
                    SettingBinding.Dropdown("Language", languageKnob, new[] { "English (US)", "English (UK)", "Filipino" }, new[] { 0f, 0.5f, 1f }, 0),
                },
                showReset: false,
                resetKnob: null);

            SettingsMenu menu = CreateMenu(startUnlocked: true);
            yield return null;

            room.Enter();
            menu.Open();
            yield return null;

            TMP_Dropdown[] dropdowns = menu.GetComponentsInChildren<TMP_Dropdown>();
            Assert.That(dropdowns.Length, Is.EqualTo(2));

            RectTransform itemRect = dropdowns[1].template.Find("Viewport/Content/Item") as RectTransform;
            Assert.That(itemRect, Is.Not.Null);
            Assert.That(itemRect.sizeDelta.y, Is.GreaterThanOrEqualTo(30f));

            dropdowns[1].Show();
            yield return null;
            Assert.That(dropdowns[1].IsExpanded, Is.True);

            menu.Close();
            yield return null;
            Assert.That(dropdowns[1].IsExpanded, Is.False);
        }

        [UnityTest]
        public IEnumerator EnteringRoomWithoutPlayerKnobs_ResetsPlayerMotorDefaults()
        {
            var playerGo = new GameObject("TestPlayer");
            playerGo.SetActive(false);
            spawned.Add(playerGo);

            var camGo = new GameObject("TestCamera");
            camGo.transform.SetParent(playerGo.transform, false);
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 70f;

            var motor = playerGo.AddComponent<PlayerMotor>();
            motor.ConfigureCamera(cam);
            playerGo.SetActive(true);
            yield return null;

            float defaultJump = motor.JumpHeight;
            float defaultFov = motor.FieldOfView;

            var jumpGo = new GameObject("Room1JumpKnob");
            spawned.Add(jumpGo);
            PlayerJumpKnob jumpKnob = jumpGo.AddComponent<PlayerJumpKnob>();

            RoomController roomWithPlayerKnob = CreateRoom(
                "Room_WithJump",
                ConventionBreak.None,
                new[] { SettingBinding.Slider("Jump Height", jumpKnob, 1f) },
                showReset: false,
                resetKnob: null);

            RecordingKnob botKnob = CreateKnob("BotKnob");
            RoomController roomWithoutPlayerKnobs = CreateRoom(
                "Room_BotsOnly",
                ConventionBreak.None,
                new[] { SettingBinding.Slider("Difficulty", botKnob, 0.5f) },
                showReset: false,
                resetKnob: null);

            yield return null;

            roomWithPlayerKnob.Enter();
            motor.FieldOfView = 95f;
            Assert.That(motor.JumpHeight, Is.EqualTo(2.4f).Within(1e-4f));

            roomWithoutPlayerKnobs.Enter();
            Assert.That(motor.JumpHeight, Is.EqualTo(defaultJump).Within(1e-4f));
            Assert.That(motor.FieldOfView, Is.EqualTo(defaultFov).Within(1e-4f));
        }

        [UnityTest]
        public IEnumerator RoomController_RaisesToastRequestedOnceOnFirstSettingChange()
        {
            RecordingKnob knob = CreateKnob("ToastKnob");
            RoomController room = CreateRoom(
                "Room_ToastTest",
                ConventionBreak.None,
                new[] { SettingBinding.Slider("Brightness", knob, 0.2f) },
                showReset: false,
                resetKnob: null,
                firstToast: "Everything is working as intended.");
            yield return null;

            int count = 0;
            string received = null;
            Action<string> handler = msg =>
            {
                count++;
                received = msg;
            };

            GameEvents.ToastRequested += handler;
            try
            {
                room.Enter();
                Assert.That(count, Is.EqualTo(0), "Silent default application must not raise toast.");

                room.ChangeSetting(0, 0.6f);
                room.ChangeSetting(0, 0.9f);
                yield return null;
            }
            finally
            {
                GameEvents.ToastRequested -= handler;
            }

            Assert.That(count, Is.EqualTo(1));
            Assert.That(received, Is.EqualTo("Everything is working as intended."));
        }

        [UnityTest]
        public IEnumerator PlayerIntegrity_RespawnAtCheckpoint_TeleportsWithoutZeroIntegrityFlash()
        {
            var respawnGo = new GameObject("CheckpointTarget");
            respawnGo.transform.position = new Vector3(3f, 0.05f, 4f);
            spawned.Add(respawnGo);

            RecordingKnob knob = CreateKnob("RoomKnob");
            var roomGo = new GameObject("Room_CheckpointTest");
            roomGo.SetActive(false);
            spawned.Add(roomGo);
            var room = roomGo.AddComponent<RoomController>();
            room.Configure("vTest", "Checkpoint", Color.cyan,
                new PatchNote("vTest", "Checkpoint", new[] { "c" }, new[] { "k" }, false),
                ConventionBreak.None, respawnGo.transform, new[] { SettingBinding.Slider("Knob", knob, 0.5f) });
            roomGo.SetActive(true);

            var playerGo = new GameObject("TestCheckpointPlayer");
            playerGo.SetActive(false);
            spawned.Add(playerGo);
            var cc = playerGo.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.height = 1.8f;
            cc.radius = 0.35f;
            var camGo = new GameObject("Cam");
            camGo.transform.SetParent(playerGo.transform, false);
            camGo.AddComponent<Camera>();
            var motor = playerGo.AddComponent<PlayerMotor>();
            motor.ConfigureCamera(camGo.GetComponent<Camera>());
            var integrity = playerGo.AddComponent<PlayerIntegrity>();
            playerGo.SetActive(true);
            yield return null;

            room.Enter();
            motor.Teleport(new Vector3(-2f, 0.05f, 10f), Quaternion.identity);

            int respawnCount = 0;
            bool sawZeroIntegrity = false;
            Action onRespawn = () => respawnCount++;
            Action<float, float> onIntegrity = (cur, max) =>
            {
                if (cur <= 0f)
                {
                    sawZeroIntegrity = true;
                }
            };

            GameEvents.PlayerRespawned += onRespawn;
            GameEvents.IntegrityChanged += onIntegrity;
            try
            {
                integrity.RespawnAtCheckpoint();
                yield return null;
            }
            finally
            {
                GameEvents.PlayerRespawned -= onRespawn;
                GameEvents.IntegrityChanged -= onIntegrity;
            }

            Assert.That(Vector3.Distance(motor.transform.position, respawnGo.transform.position), Is.LessThan(0.5f));
            Assert.That(respawnCount, Is.EqualTo(1));
            Assert.That(sawZeroIntegrity, Is.False);
            Assert.That(integrity.Current, Is.EqualTo(integrity.Max));
        }

        void EnsureEventSystem()
        {
            if (EventSystem.current != null)
            {
                return;
            }

            var esGo = new GameObject("TestEventSystem", typeof(EventSystem));
            spawned.Add(esGo);
        }

        RecordingKnob CreateKnob(string name)
        {
            var go = new GameObject(name);
            spawned.Add(go);
            return go.AddComponent<RecordingKnob>();
        }

        RoomController CreateRoom(string name, ConventionBreak breaks, SettingBinding[] bindings,
            bool showReset, SettingKnob resetKnob, string firstToast = "")
        {
            var go = new GameObject(name);
            go.SetActive(false);
            spawned.Add(go);

            var room = go.AddComponent<RoomController>();
            room.Configure("vTest", name, Color.cyan, new PatchNote("vTest", name, new[] { "c" }, new[] { "k" }, false),
                breaks, go.transform, bindings);
            room.ConfigureReset(showReset, resetKnob);
            room.ConfigureToast(firstToast);
            go.SetActive(true);
            return room;
        }

        SettingsMenu CreateMenu(bool startUnlocked)
        {
            var go = new GameObject("TestSettingsMenu");
            go.SetActive(false);
            spawned.Add(go);

            var menu = go.AddComponent<SettingsMenu>();
            menu.ConfigureStartUnlocked(startUnlocked);
            go.SetActive(true);
            return menu;
        }
    }
}
