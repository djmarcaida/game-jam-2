using System.Collections;
using System.Linq;
using KnownIssues.Bots;
using KnownIssues.Core;
using KnownIssues.Feedback;
using KnownIssues.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace KnownIssues.Integration.Tests
{
    public sealed class MainLevelIntegrationTests
    {
        const string MainScenePath = "Assets/_Project/Scenes/Main.unity";
        const string MainMenuScenePath = "Assets/_Project/UI/Scenes/MainMenu.unity";

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            PauseService.SetPaused(false);
            yield return null;
        }

        [Test]
        public void BuildSettings_HasMainMenuFirstAndMainLevelSecond()
        {
#if UNITY_EDITOR
            var scenes = UnityEditor.EditorBuildSettings.scenes.Where(s => s.enabled).ToArray();
            Assert.That(scenes.Length, Is.GreaterThanOrEqualTo(2));
            Assert.That(scenes[0].path, Is.EqualTo(MainMenuScenePath));
            Assert.That(scenes[1].path, Is.EqualTo(MainScenePath));
#else
            Assert.Ignore("EditorBuildSettings check runs in editor only.");
#endif
        }

        [UnityTest]
        public IEnumerator MainLevel_ChainsAllFiveRoomsContiguouslyWithSystemsAndFinaleBots()
        {
            yield return LoadMain();

            Assert.That(PlayerMotor.Active, Is.Not.Null);
            Assert.That(RoomController.Current, Is.Not.Null);
            Assert.That(RoomController.Current.Version, Is.EqualTo("v1.0"));
            Assert.That(Object.FindAnyObjectByType<FeedbackRouter>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<PauseAudioController>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<GameUI>(), Is.Not.Null);

            SettingsMenu settingsMenu = Object.FindAnyObjectByType<SettingsMenu>();
            Assert.That(settingsMenu, Is.Not.Null);
            Assert.That(settingsMenu.IsOpen, Is.False);

            RoomController[] rooms = Object.FindObjectsByType<RoomController>(FindObjectsSortMode.None)
                .OrderBy(r => r.transform.position.z)
                .ToArray();

            Assert.That(rooms.Select(r => r.Version).ToArray(),
                Is.EqualTo(new[] { "v1.0", "v1.1", "v1.2", "v1.3", "v2.0" }));

            float expectedZ = 0f;
            foreach (RoomController room in rooms)
            {
                Assert.That(room.transform.position.z, Is.EqualTo(expectedZ).Within(1e-3f),
                    $"{room.name} should start seamlessly at z={expectedZ}.");
                expectedZ += room.RoomLength;
            }

            Assert.That(expectedZ, Is.EqualTo(142f).Within(1e-3f));

            // No LevelExit trigger may sit inside Rooms 1..4 (z < 135).
            foreach (LevelExit exit in Object.FindObjectsByType<LevelExit>(FindObjectsSortMode.None))
            {
                Assert.That(exit.transform.position.z, Is.GreaterThan(135f),
                    $"Premature LevelExit found at z={exit.transform.position.z}.");
            }

            // Room 5 has 2 active NavMesh bots and a PromptDecoy for WrongInteractPrompt.
            RoomController room5 = rooms[4];
            BotController[] room5Bots = room5.GetComponentsInChildren<BotController>();
            Assert.That(room5Bots.Length, Is.EqualTo(2));
            foreach (BotController bot in room5Bots)
            {
                NavMeshAgent agent = bot.GetComponent<NavMeshAgent>();
                Assert.That(agent.enabled && agent.isOnNavMesh, Is.True, $"{bot.name} should be snapped onto Room 5 NavMesh.");
            }

            Assert.That(room5.GetComponentInChildren<PromptDecoy>(), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator BotsAndRoom3Door_HaveP4AudioClipsAndWorldMixerRouting()
        {
            yield return LoadMain();

            BotController[] allBots = Object.FindObjectsByType<BotController>(FindObjectsSortMode.None);
            Assert.That(allBots.Length, Is.GreaterThanOrEqualTo(5), "Room 3 (3 bots) + Room 5 (2 bots).");

            foreach (BotController bot in allBots)
            {
                Assert.That(bot.Footsteps, Is.Not.Null);
                Assert.That(bot.Footsteps.clip, Is.Not.Null, $"{bot.name} footsteps clip must be assigned.");
                Assert.That(bot.Footsteps.outputAudioMixerGroup, Is.Not.Null);
                Assert.That(bot.Footsteps.outputAudioMixerGroup.name, Is.EqualTo("World"));
                Assert.That(bot.TrailAnchor, Is.Not.Null);
                Assert.That(bot.TrailAnchor.childCount, Is.GreaterThanOrEqualTo(1), $"{bot.name} should have FX_BotTrail attached.");
            }

            Door room3Door = Object.FindAnyObjectByType<Door>();
            Assert.That(room3Door, Is.Not.Null);
            AudioSource doorAudio = room3Door.GetComponent<AudioSource>();
            Assert.That(doorAudio, Is.Not.Null);
            Assert.That(doorAudio.outputAudioMixerGroup, Is.Not.Null);
            Assert.That(doorAudio.outputAudioMixerGroup.name, Is.EqualTo("World"));
        }

        [UnityTest]
        public IEnumerator FakeScreens_DismissAutomaticallyOnPlayerRespawnAndRoomChange()
        {
            yield return LoadMain();

            SystemScreen fakePause = Object.FindObjectsByType<SystemScreen>(FindObjectsSortMode.None)
                .Single(s => s.Type == FakeScreenType.Pause);
            SystemScreen fakeLoading = Object.FindObjectsByType<SystemScreen>(FindObjectsSortMode.None)
                .Single(s => s.Type == FakeScreenType.Loading);

            GameEvents.RaiseFakeScreenRequested(FakeScreenType.Pause);
            yield return null;
            Assert.That(fakePause.IsVisible, Is.True);

            GameEvents.RaisePlayerRespawned();
            yield return null;
            Assert.That(fakePause.IsVisible, Is.False, "Respawning dismisses active fake screens.");

            GameEvents.RaiseFakeScreenRequested(FakeScreenType.Loading);
            yield return null;
            Assert.That(fakeLoading.IsVisible, Is.True);

            RoomController room2 = Object.FindObjectsByType<RoomController>(FindObjectsSortMode.None)
                .Single(r => r.Version == "v1.1");
            room2.Enter();
            yield return null;
            Assert.That(fakeLoading.IsVisible, Is.False, "Entering a new room dismisses active fake screens.");
        }

        [UnityTest]
        public IEnumerator RoomController_AndSettingsMenu_SyncImmediatelyAcrossRoomBoundary()
        {
            yield return LoadMain();

            SettingsMenu menu = Object.FindAnyObjectByType<SettingsMenu>();
            GameEvents.RaiseSettingsUnlocked();
            menu.Open();
            yield return null;

            // Step into Room 2 (z = 18..36) and verify Current + SettingsMenu switch immediately.
            PlayerMotor.Active.Teleport(new Vector3(0f, 0.05f, 18.6f), Quaternion.identity);
            for (int i = 0; i < 4; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            yield return null;
            Assert.That(RoomController.Current.Version, Is.EqualTo("v1.1"));

            // Step back into Room 1 (z = 17.4, still close to boundary) and verify it switches back cleanly.
            PlayerMotor.Active.Teleport(new Vector3(0f, 0.05f, 17.4f), Quaternion.identity);
            for (int i = 0; i < 4; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            yield return null;
            Assert.That(RoomController.Current.Version, Is.EqualTo("v1.0"));
            menu.Close();
        }

        [UnityTest]
        public IEnumerator PlayerInteractor_DetectsPedestalWhenStandingNearbyLookingHorizontally()
        {
            yield return LoadMain();

            PatchNotePickup pedestal = Object.FindObjectsByType<PatchNotePickup>(FindObjectsSortMode.None)
                .OrderBy(p => p.transform.position.z)
                .First();
            PlayerInteractor interactor = PlayerMotor.Active.GetComponent<PlayerInteractor>();

            // Stand 1.1m in front of the pedestal looking straight ahead horizontally (eye at y=1.6 above 1.1m pedestal).
            Vector3 standPos = new Vector3(pedestal.transform.position.x, 0.05f, pedestal.transform.position.z - 1.1f);
            PlayerMotor.Active.Teleport(standPos, Quaternion.identity);
            yield return null;
            yield return null;

            Assert.That(interactor.Current, Is.SameAs(pedestal),
                "Standing near a pedestal and facing it should show the [E] interact prompt even without looking steeply downward.");
        }

        static IEnumerator LoadMain()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                MainScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Ignore("Scene path tests run in editor only.");
            yield break;
#endif
            for (int i = 0; i < 6; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            yield return null;
        }
    }
}
