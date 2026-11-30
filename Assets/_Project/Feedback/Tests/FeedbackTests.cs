using System.Collections;
using System.Collections.Generic;
using KnownIssues.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace KnownIssues.Feedback.Tests
{
    public sealed class FeedbackTests
    {
        const string SandboxPath = "Assets/_Project/Scenes/Sandbox/Sandbox_P4_Feedback.unity";
        const string MixerPath = "Assets/_Project/Feedback/Audio/MainAudioMixer.mixer";
        const string FeedbackSystemsPath = "Assets/_Project/Feedback/Prefabs/FeedbackSystems.prefab";
        const string SteamVentPath = "Assets/_Project/Feedback/Prefabs/SteamVent.prefab";

        readonly List<GameObject> spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            PauseService.SetPaused(false);
            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                if (spawned[i] != null)
                {
                    Object.DestroyImmediate(spawned[i]);
                }
            }

            spawned.Clear();
        }

        [Test]
        public void MainAudioMixer_HasExpectedGroupsAndSnapshots()
        {
#if UNITY_EDITOR
            AudioMixer mixer = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            Assert.That(mixer, Is.Not.Null, "MainAudioMixer.mixer must exist.");
            Assert.That(mixer.FindMatchingGroups("Music").Length, Is.GreaterThan(0));
            Assert.That(mixer.FindMatchingGroups("World").Length, Is.GreaterThan(0));
            Assert.That(mixer.FindMatchingGroups("SFX").Length, Is.GreaterThan(0));
            Assert.That(mixer.FindMatchingGroups("UI").Length, Is.GreaterThan(0));
            Assert.That(mixer.FindSnapshot("Normal"), Is.Not.Null);
            Assert.That(mixer.FindSnapshot("Paused"), Is.Not.Null);
#else
            Assert.Ignore("AssetDatabase checks run in the editor only.");
#endif
        }

        [UnityTest]
        public IEnumerator FeedbackRouter_ThrottlesRapidSliderChangesPerKnob()
        {
            var routerGo = new GameObject("TestFeedbackRouter");
            spawned.Add(routerGo);
            var router = routerGo.AddComponent<FeedbackRouter>();
            router.Configure(null, null, null, null, null, null, cooldown: 0.12f);

            var knobA = CreateTestKnob("KnobA", new Vector3(2f, 0f, 3f));
            var knobB = CreateTestKnob("KnobB", new Vector3(-4f, 1f, 6f));
            yield return null;

            for (int i = 0; i < 5; i++)
            {
                knobA.Set(i * 0.2f);
            }

            Assert.That(router.TotalKnobFeedbackCount, Is.EqualTo(1));
            Assert.That(router.LastFeedbackKnob, Is.SameAs(knobA));

            // A different knob fires immediately without waiting for KnobA's cooldown.
            knobB.Set(0.75f);
            Assert.That(router.TotalKnobFeedbackCount, Is.EqualTo(2));
            Assert.That(router.LastFeedbackKnob, Is.SameAs(knobB));

            yield return new WaitForSecondsRealtime(0.15f);
            knobA.Set(1f);
            Assert.That(router.TotalKnobFeedbackCount, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator FeedbackRouter_PlaysAtKnobFeedbackPoint()
        {
            var routerGo = new GameObject("TestFeedbackRouter");
            spawned.Add(routerGo);
            var router = routerGo.AddComponent<FeedbackRouter>();
            router.Configure(null, null, null, null, null, null, cooldown: 0f);

            Vector3 expected = new Vector3(5.5f, 2.25f, -3.5f);
            var knob = CreateTestKnob("PositionedKnob", expected);
            yield return null;

            knob.Set(0.6f);
            Assert.That(Vector3.Distance(router.LastFeedbackPosition, expected), Is.LessThan(1e-4f));
        }

        [UnityTest]
        public IEnumerator PauseAudioController_RealPauseMufflesAndChimes_FakeScreenDoesNot()
        {
#if UNITY_EDITOR
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(FeedbackSystemsPath);
            Assert.That(prefab, Is.Not.Null);
            GameObject instance = Object.Instantiate(prefab);
            spawned.Add(instance);
            var controller = instance.GetComponent<PauseAudioController>();
            Assert.That(controller, Is.Not.Null);
#else
            var go = new GameObject("TestPauseAudio");
            spawned.Add(go);
            var controller = go.AddComponent<PauseAudioController>();
#endif
            yield return null;

            Assert.That(controller.IsMuffled, Is.False);
            Assert.That(controller.RealPauseChimeCount, Is.EqualTo(0));

            GameEvents.RaiseFakeScreenRequested(FakeScreenType.Pause);
            yield return null;
            Assert.That(controller.IsMuffled, Is.False, "Fake screens must never muffle audio.");
            Assert.That(controller.RealPauseChimeCount, Is.EqualTo(0));

            PauseService.SetPaused(true);
            yield return null;
            Assert.That(controller.IsMuffled, Is.True);
            Assert.That(controller.RealPauseChimeCount, Is.EqualTo(1));

            PauseService.SetPaused(false);
            yield return null;
            Assert.That(controller.IsMuffled, Is.False);
        }

        [UnityTest]
        public IEnumerator VentKnob_ScalesStrengthAndLaunchesPlayerOnlyAboveThreshold()
        {
#if UNITY_EDITOR
            GameObject ventPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(SteamVentPath);
            Assert.That(ventPrefab, Is.Not.Null);
            GameObject ventGo = Object.Instantiate(ventPrefab, new Vector3(0f, 0f, 0f), Quaternion.identity);
            spawned.Add(ventGo);
            SteamVent vent = ventGo.GetComponent<SteamVent>();
            VentKnob knob = ventGo.GetComponent<VentKnob>();
#else
            Assert.Ignore("Prefab checks run in editor.");
            yield break;
#endif
            var playerGo = new GameObject("TestVentPlayer");
            playerGo.SetActive(false);
            spawned.Add(playerGo);
            var cc = playerGo.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.height = 1.8f;
            cc.radius = 0.35f;

            var camGo = new GameObject("Cam");
            camGo.transform.SetParent(playerGo.transform, false);
            Camera cam = camGo.AddComponent<Camera>();
            var motor = playerGo.AddComponent<PlayerMotor>();
            // PlayerMotor locates child Camera in Awake.
            Assert.That(cam, Is.Not.Null);
            playerGo.transform.position = new Vector3(0f, 0.2f, 0f);
            playerGo.SetActive(true);
            yield return null;

            knob.Set(0.1f);
            Assert.That(vent.IsLifting, Is.False);
            Assert.That(vent.Strength, Is.EqualTo(0.1f).Within(1e-4f));

            knob.Set(1.0f);
            Assert.That(vent.IsLifting, Is.True);
            Assert.That(vent.Strength, Is.EqualTo(1.0f).Within(1e-4f));

            float startY = playerGo.transform.position.y;
            for (int i = 0; i < 6; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            yield return null;
            Assert.That(playerGo.transform.position.y, Is.GreaterThan(startY + 0.05f),
                "Active SteamVent should launch an overlapping PlayerMotor upward.");
        }

        [UnityTest]
        public IEnumerator Room2Sandbox_HasFourRelabelledBindingsInvertedTogglesAndFeedbackSystems()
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

            RoomController room = RoomController.Current;
            Assert.That(room, Is.Not.Null);
            Assert.That(room.Version, Is.EqualTo("v1.1"));
            Assert.That(room.Breaks(ConventionBreak.InvertedToggles), Is.True);
            Assert.That(room.SettingCount, Is.EqualTo(4));

            Assert.That(Object.FindAnyObjectByType<FeedbackRouter>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<PauseAudioController>(), Is.Not.Null);

            Assert.That(room.GetSetting(0).Label, Is.EqualTo("Brightness"));
            Assert.That(room.GetSetting(0).Target, Is.InstanceOf<PlayerJumpKnob>());

            Assert.That(room.GetSetting(1).Label, Is.EqualTo("Subtitles"));
            Assert.That(room.GetSetting(1).Target, Is.InstanceOf<TransformKnob>());

            Assert.That(room.GetSetting(2).Label, Is.EqualTo("Master Volume"));
            Assert.That(room.GetSetting(2).Target, Is.InstanceOf<VentKnob>());

            Assert.That(room.GetSetting(3).Label, Is.EqualTo("Field of View"));
            Assert.That(room.GetSetting(3).Target, Is.InstanceOf<PlayerFovKnob>());
        }

        TestKnob CreateTestKnob(string name, Vector3 feedbackPointPos)
        {
            var go = new GameObject(name);
            spawned.Add(go);
            var point = new GameObject("Point");
            point.transform.position = feedbackPointPos;
            point.transform.SetParent(go.transform, true);

            var knob = go.AddComponent<TestKnob>();
            knob.CustomFeedbackPoint = point.transform;
            return knob;
        }

        sealed class TestKnob : SettingKnob
        {
            public Transform CustomFeedbackPoint { get; set; }
            public override Transform FeedbackPoint => CustomFeedbackPoint != null ? CustomFeedbackPoint : base.FeedbackPoint;
            protected override void OnValueChanged(float value01, bool instant) { }
        }
    }
}
