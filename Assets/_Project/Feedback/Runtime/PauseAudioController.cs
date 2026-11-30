using KnownIssues.Core;
using UnityEngine;
using UnityEngine.Audio;

namespace KnownIssues.Feedback
{
    /// <summary>
    /// Controls the <see cref="AudioMixer"/> snapshot for real system pauses vs. fake screens.
    /// Real pauses (patch notes, real win) muffle world audio and play a clear UI chime;
    /// fake screens never touch the mixer.
    /// </summary>
    public sealed class PauseAudioController : MonoBehaviour
    {
        [SerializeField] AudioMixer mixer;
        [SerializeField] AudioMixerSnapshot normalSnapshot;
        [SerializeField] AudioMixerSnapshot pausedSnapshot;
        [SerializeField, Min(0f)] float transitionSeconds = 0.15f;

        [Header("UI Audio (Never Muffled)")]
        [SerializeField] AudioSource uiSource;
        [SerializeField] AudioClip realPauseChime;
        [SerializeField] AudioClip menuOpenClip;
        [SerializeField] AudioClip menuCloseClip;
        [SerializeField] AudioClip levelCompleteClip;

        public bool IsMuffled { get; private set; }
        public int RealPauseChimeCount { get; private set; }
        public AudioMixer Mixer => mixer;
        public AudioMixerSnapshot NormalSnapshot => normalSnapshot;
        public AudioMixerSnapshot PausedSnapshot => pausedSnapshot;

        void Start()
        {
            ApplyPausedState(PauseService.IsPaused, playChime: false, immediate: true);
        }

        void OnEnable()
        {
            GameEvents.RealPauseChanged += OnRealPauseChanged;
            GameEvents.SettingsMenuToggled += OnSettingsMenuToggled;
            GameEvents.LevelCompleted += OnLevelCompleted;
        }

        void OnDisable()
        {
            GameEvents.RealPauseChanged -= OnRealPauseChanged;
            GameEvents.SettingsMenuToggled -= OnSettingsMenuToggled;
            GameEvents.LevelCompleted -= OnLevelCompleted;
            ApplyPausedState(false, playChime: false, immediate: true);
        }

        void OnRealPauseChanged(bool paused)
        {
            ApplyPausedState(paused, playChime: paused, immediate: false);
        }

        void OnSettingsMenuToggled(bool open)
        {
            PlayUiClip(open ? menuOpenClip : menuCloseClip);
        }

        void OnLevelCompleted()
        {
            PlayUiClip(levelCompleteClip != null ? levelCompleteClip : realPauseChime);
        }

        void ApplyPausedState(bool paused, bool playChime, bool immediate)
        {
            IsMuffled = paused;
            AudioMixerSnapshot target = paused ? pausedSnapshot : normalSnapshot;
            if (target != null)
            {
                target.TransitionTo(immediate ? 0f : transitionSeconds);
            }

            if (playChime)
            {
                RealPauseChimeCount++;
                PlayUiClip(realPauseChime);
            }
        }

        void PlayUiClip(AudioClip clip)
        {
            if (uiSource != null && clip != null)
            {
                uiSource.PlayOneShot(clip);
            }
        }

        internal void Configure(AudioMixer newMixer, AudioMixerSnapshot normal, AudioMixerSnapshot paused,
            AudioSource newUiSource, AudioClip chime, AudioClip openClip, AudioClip closeClip, AudioClip completeClip)
        {
            mixer = newMixer;
            normalSnapshot = normal;
            pausedSnapshot = paused;
            uiSource = newUiSource;
            realPauseChime = chime;
            menuOpenClip = openClip;
            menuCloseClip = closeClip;
            levelCompleteClip = completeClip;
        }
    }
}
