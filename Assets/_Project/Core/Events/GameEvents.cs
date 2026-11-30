using System;
using UnityEngine;

namespace KnownIssues.Core
{
    /// <summary>
    /// Static event hub. Packages talk through these events instead of referencing each other,
    /// so Bots, UI and Feedback can be built in parallel against Core only.
    /// Subscribe in OnEnable and unsubscribe in OnDisable.
    /// </summary>
    public static class GameEvents
    {
        /// <summary>The player walked into a room. Raised once per entry.</summary>
        public static event Action<RoomController> RoomEntered;

        /// <summary>A setting changed a knob with feedback. Feedback plays sound and particles at knob.FeedbackPoint.</summary>
        public static event Action<SettingKnob, float> SettingApplied;

        /// <summary>Integrity changed: (current, max).</summary>
        public static event Action<float, float> IntegrityChanged;

        /// <summary>The player took damage: (amount, position of the source).</summary>
        public static event Action<float, Vector3> PlayerDamaged;

        /// <summary>The player respawned at the current room's respawn point.</summary>
        public static event Action PlayerRespawned;

        /// <summary>Something asked the UI to show a fake screen.</summary>
        public static event Action<FakeScreenType> FakeScreenRequested;

        /// <summary>The game really paused (true) or resumed (false). Only PauseService raises this.</summary>
        public static event Action<bool> RealPauseChanged;

        /// <summary>The player opened a patch note. The UI shows the card.</summary>
        public static event Action<PatchNote> PatchNoteOpened;

        /// <summary>The Settings menu became available to the player.</summary>
        public static event Action SettingsUnlocked;

        /// <summary>The Settings menu opened (true) or closed (false).</summary>
        public static event Action<bool> SettingsMenuToggled;

        /// <summary>The object the player is looking at changed. Null when nothing is in reach.</summary>
        public static event Action<IInteractable> InteractTargetChanged;

        /// <summary>The player reached the real exit.</summary>
        public static event Action LevelCompleted;

        /// <summary>Something asked the HUD to show a short toast message.</summary>
        public static event Action<string> ToastRequested;

        public static void RaiseRoomEntered(RoomController room) => RoomEntered?.Invoke(room);
        public static void RaiseSettingApplied(SettingKnob knob, float value01) => SettingApplied?.Invoke(knob, value01);
        public static void RaiseIntegrityChanged(float current, float max) => IntegrityChanged?.Invoke(current, max);
        public static void RaisePlayerDamaged(float amount, Vector3 sourcePosition) => PlayerDamaged?.Invoke(amount, sourcePosition);
        public static void RaisePlayerRespawned() => PlayerRespawned?.Invoke();
        public static void RaiseFakeScreenRequested(FakeScreenType screen) => FakeScreenRequested?.Invoke(screen);
        public static void RaisePatchNoteOpened(PatchNote note) => PatchNoteOpened?.Invoke(note);
        public static void RaiseSettingsUnlocked() => SettingsUnlocked?.Invoke();
        public static void RaiseSettingsMenuToggled(bool open) => SettingsMenuToggled?.Invoke(open);
        public static void RaiseInteractTargetChanged(IInteractable target) => InteractTargetChanged?.Invoke(target);
        public static void RaiseLevelCompleted() => LevelCompleted?.Invoke();
        public static void RaiseToastRequested(string message) => ToastRequested?.Invoke(message);

        // Kept internal so nothing but PauseService can claim a real pause.
        internal static void RaiseRealPauseChanged(bool paused) => RealPauseChanged?.Invoke(paused);

        // Static events survive between Play sessions when domain reload is off. Clear them on entry.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode()
        {
            RoomEntered = null;
            SettingApplied = null;
            IntegrityChanged = null;
            PlayerDamaged = null;
            PlayerRespawned = null;
            FakeScreenRequested = null;
            RealPauseChanged = null;
            PatchNoteOpened = null;
            SettingsUnlocked = null;
            SettingsMenuToggled = null;
            InteractTargetChanged = null;
            LevelCompleted = null;
            ToastRequested = null;
        }
    }
}
