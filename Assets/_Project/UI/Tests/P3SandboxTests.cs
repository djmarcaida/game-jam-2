using System.Collections;
using System.Linq;
using KnownIssues.Core;
using KnownIssues.Feedback;
using KnownIssues.UI.Room4;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace KnownIssues.UI.Tests
{
    /// <summary>
    /// Play-mode checks of the rules of the lies in the P3 sandbox: fake screens never pause, real ones do,
    /// and the three Room 4 beats fire. Unexpected errors in the log fail these tests.
    /// </summary>
    public sealed class P3SandboxTests
    {
        const string SandboxPath = "Assets/_Project/Scenes/Sandbox/Sandbox_P3_UI.unity";

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            PauseService.SetPaused(false);
            yield return null;
        }

        [UnityTest]
        public IEnumerator GameUI_SpawnsItselfInTheSandbox()
        {
            yield return LoadSandbox();
            Assert.That(Object.FindObjectsByType<GameUI>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(RoomController.Current, Is.Not.Null);
            Assert.That(RoomController.Current.Version, Is.EqualTo("v1.3"));
        }

        [UnityTest]
        public IEnumerator FakeScreen_NeverPausesAndClosesItself()
        {
            yield return LoadSandbox();
            GameEvents.RaiseFakeScreenRequested(FakeScreenType.Pause);
            yield return null;

            SystemScreen pause = Screen(FakeScreenType.Pause);
            Assert.That(pause.IsVisible, Is.True);
            Assert.That(pause.IsReal, Is.False);
            Assert.That(PauseService.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            yield return new WaitForSecondsRealtime(GameUI.Instance.FakeSeconds(FakeScreenType.Pause) + 0.3f);
            Assert.That(pause.IsVisible, Is.False, "Fake screens time out.");
        }

        [UnityTest]
        public IEnumerator PatchNote_IsARealPauseAndClosesCleanly()
        {
            yield return LoadSandbox();
            GameEvents.RaisePatchNoteOpened(RoomController.Current.PatchNote);
            yield return null;

            PatchNoteCardView card = Object.FindAnyObjectByType<PatchNoteCardView>();
            Assert.That(card.IsOpen, Is.True);
            Assert.That(PauseService.IsPaused, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0f));

            card.Close();
            yield return null;
            Assert.That(card.IsOpen, Is.False);
            Assert.That(PauseService.IsPaused, Is.False);
        }

        [UnityTest]
        public IEnumerator LevelCompleted_ShowsTheRealEndScreen()
        {
            yield return LoadSandbox();
            GameEvents.RaiseLevelCompleted();
            yield return null;

            SystemScreen victory = Screen(FakeScreenType.Victory);
            Assert.That(victory.IsVisible, Is.True);
            Assert.That(victory.IsReal, Is.True);
            Assert.That(PauseService.IsPaused, Is.True);
        }

        [UnityTest]
        public IEnumerator Chime_PlaysForRealScreensOnly()
        {
            yield return LoadSandbox();
            PauseAudioController audio = Object.FindAnyObjectByType<PauseAudioController>();
            Assert.That(audio, Is.Not.Null, "The P3 sandbox should contain P4's FeedbackSystems.");
            int before = audio.RealPauseChimeCount;

            GameEvents.RaiseFakeScreenRequested(FakeScreenType.Pause);
            yield return null;
            Assert.That(audio.RealPauseChimeCount, Is.EqualTo(before), "Fake screens never chime.");
            Assert.That(audio.IsMuffled, Is.False, "Fake screens never muffle the world.");

            GameEvents.RaisePatchNoteOpened(RoomController.Current.PatchNote);
            yield return null;
            Assert.That(audio.RealPauseChimeCount, Is.EqualTo(before + 1), "Real screens chime exactly once.");
            Object.FindAnyObjectByType<PatchNoteCardView>().Close();
        }

        [UnityTest]
        public IEnumerator FakeGameOverRetry_SendsThePlayerBackToTheRoomStart()
        {
            yield return LoadSandbox();
            Transform room = RoomController.Current.transform;
            PlayerMotor.Active.Teleport(room.TransformPoint(new Vector3(0f, 0.05f, 15f)), room.rotation);
            GameEvents.RaiseFakeScreenRequested(FakeScreenType.GameOver);
            yield return null;

            Screen(FakeScreenType.GameOver).Primary.onClick.Invoke();
            yield return null;

            float distance = Vector3.Distance(PlayerMotor.Active.transform.position, RoomController.Current.RespawnPoint.position);
            Assert.That(distance, Is.LessThan(0.5f), "Retry is the trap: it really restarts the room.");
            Assert.That(Screen(FakeScreenType.GameOver).IsVisible, Is.False);
        }

        [UnityTest]
        public IEnumerator Room4_FakePauseWakesTheChaser()
        {
            yield return LoadSandbox();
            CorridorSentry chaser = Object.FindObjectsByType<CorridorSentry>(FindObjectsSortMode.None).Single(s => s.name == "Sentry_Chaser");
            Vector3 start = chaser.transform.position;

            Transform room = RoomController.Current.transform;
            PlayerMotor.Active.Teleport(room.TransformPoint(new Vector3(0f, 0.05f, 10f)), room.rotation);
            yield return Walk(0.6f);

            Assert.That(Screen(FakeScreenType.Pause).IsVisible, Is.True, "Walking through z 11 shows the fake pause.");
            yield return new WaitForSeconds(0.5f);
            Assert.That(Vector3.Distance(chaser.transform.position, start), Is.GreaterThan(0.5f), "The chaser walks while the game claims to be paused.");
        }

        [UnityTest]
        public IEnumerator Room4_TrapDoorDropsThePlayerIntoTheLowerCorridorUnderAFakeGameOver()
        {
            yield return LoadSandbox();
            Transform room = RoomController.Current.transform;
            PlayerMotor.Active.Teleport(room.TransformPoint(new Vector3(0f, 0.1f, 27f)), room.rotation);

            float waited = 0f;
            bool sawGameOver = false;
            while (waited < 2.5f)
            {
                sawGameOver |= Screen(FakeScreenType.GameOver).IsVisible;
                waited += Time.deltaTime;
                yield return null;
            }

            float localY = room.InverseTransformPoint(PlayerMotor.Active.transform.position).y;
            Assert.That(localY, Is.LessThan(-3f), "The player lands in the lower corridor.");
            Assert.That(sawGameOver, Is.True, "GAME OVER shows during the fall.");
            Assert.That(PauseService.IsPaused, Is.False);
        }

        static SystemScreen Screen(FakeScreenType type) =>
            Object.FindObjectsByType<SystemScreen>(FindObjectsSortMode.None).Single(s => s.Type == type);

        // Nudges the player forward a little so the trigger sees them move into it.
        static IEnumerator Walk(float metres)
        {
            Transform player = PlayerMotor.Active.transform;
            CharacterController body = player.GetComponent<CharacterController>();
            for (int i = 0; i < 20; i++)
            {
                body.Move(player.forward * (metres / 20f));
                yield return new WaitForFixedUpdate();
            }
        }

        static IEnumerator LoadSandbox()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                SandboxPath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Ignore("Sandbox tests run in the editor only.");
            yield break;
#endif
            for (int i = 0; i < 5; i++)
            {
                yield return new WaitForFixedUpdate();
            }
        }
    }
}
