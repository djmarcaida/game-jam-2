using KnownIssues.Core;
using UnityEngine;
using UnityEngine.Audio;

namespace KnownIssues.UI
{
    /// <summary>
    /// Root of all in-game P3 UI: HUD, interaction prompt, toasts, patch-note card, fake screens and the real
    /// end screen. It builds every canvas in code, so the prefab only carries the settings below.
    /// <see cref="GameUIBootstrap"/> spawns it in any scene that has a player, so nobody has to place it.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class GameUI : MonoBehaviour
    {
        public const int HudOrder = 10;
        public const int ScreenOrder = 90; // under P1's Settings menu (100), so Settings opens over a fake pause
        public const int CardOrder = 120;
        public const int ToastOrder = 130;

        [Header("Animator controllers (built by Working as Intended > P3 > Build UI Assets)")]
        [SerializeField] RuntimeAnimatorController screenController;
        [SerializeField] RuntimeAnimatorController toastController;
        [SerializeField] RuntimeAnimatorController cardController;

        [Header("Audio (P4 can replace these)")]
        [Tooltip("Plays when a REAL system screen opens. Empty uses a generated chime.")]
        [SerializeField] AudioClip chimeClip;
        [Tooltip("Mixer group for the chime. Should not be muffled by the Paused snapshot.")]
        [SerializeField] AudioMixerGroup uiMixerGroup;

        [Header("Fake screens")]
        [Tooltip("Optional glitch particle prefab from P4. Spawned in front of the camera while a fake screen is up.")]
        [SerializeField] GameObject glitchEdgePrefab;
        [SerializeField, Min(0.5f)] float fakePauseSeconds = 5f;
        [SerializeField, Min(0.5f)] float fakeGameOverSeconds = 5f;
        [SerializeField, Min(0.5f)] float fakeLoadingSeconds = 7f;
        [SerializeField, Min(0.5f)] float fakeVictorySeconds = 12f;

        [Header("Scenes")]
        [SerializeField] string mainMenuScene = "MainMenu";

        AudioSource uiAudio;
        bool settingsMenuOpen;

        public static GameUI Instance { get; private set; }

        public RuntimeAnimatorController ScreenController => screenController;
        public RuntimeAnimatorController ToastController => toastController;
        public RuntimeAnimatorController CardController => cardController;
        public GameObject GlitchEdgePrefab => glitchEdgePrefab;
        public string MainMenuScene => mainMenuScene;

        public float FakeSeconds(FakeScreenType type) => type switch
        {
            FakeScreenType.Pause => fakePauseSeconds,
            FakeScreenType.GameOver => fakeGameOverSeconds,
            FakeScreenType.Loading => fakeLoadingSeconds,
            _ => fakeVictorySeconds
        };

        /// <summary>The chime that marks a real system screen. Fake screens never call this.</summary>
        public void PlayRealChime()
        {
            uiAudio.PlayOneShot(chimeClip != null ? chimeClip : ProceduralClips.Chime);
        }

        /// <summary>Frees the mouse for a real system screen.</summary>
        public static void ReleaseCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>Locks the mouse again, unless the Settings menu still needs it.</summary>
        public void RestoreCursor()
        {
            if (settingsMenuOpen || PauseService.IsPaused || PlayerMotor.Active == null)
            {
                return;
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            uiAudio = gameObject.AddComponent<AudioSource>();
            uiAudio.playOnAwake = false;
            uiAudio.spatialBlend = 0f;
            uiAudio.ignoreListenerPause = true;
            uiAudio.outputAudioMixerGroup = uiMixerGroup;

            Canvas hud = Retro.Canvas("HUD", transform, HudOrder, false);
            hud.gameObject.AddComponent<HudView>().Build(this);
            hud.gameObject.AddComponent<InteractPromptView>().Build(this);

            Canvas screens = Retro.Canvas("Screens", transform, ScreenOrder, true);
            screens.gameObject.AddComponent<ScreenDirector>().Build(this);

            Canvas card = Retro.Canvas("PatchNoteCard", transform, CardOrder, true);
            card.gameObject.AddComponent<PatchNoteCardView>().Build(this);

            Canvas toasts = Retro.Canvas("Toasts", transform, ToastOrder, false);
            toasts.gameObject.AddComponent<ToastStack>().Build(this);

            if (Application.isEditor || Debug.isDebugBuild)
            {
                gameObject.AddComponent<UIDebugHotkeys>();
            }
        }

        void OnEnable() => GameEvents.SettingsMenuToggled += OnSettingsMenuToggled;

        void OnDisable() => GameEvents.SettingsMenuToggled -= OnSettingsMenuToggled;

        void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        void OnSettingsMenuToggled(bool open) => settingsMenuOpen = open;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => Instance = null;
    }
}
