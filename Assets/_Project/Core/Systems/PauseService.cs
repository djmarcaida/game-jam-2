using UnityEngine;

namespace KnownIssues.Core
{
    /// <summary>
    /// The only way to really pause. Real system screens (patch notes, the real end screen) use it,
    /// fake screens never do: that difference is one of the honest tells.
    /// </summary>
    public static class PauseService
    {
        public static bool IsPaused { get; private set; }

        public static void SetPaused(bool paused)
        {
            if (IsPaused == paused)
            {
                return;
            }

            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            GameEvents.RaiseRealPauseChanged(paused);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode()
        {
            IsPaused = false;
            Time.timeScale = 1f;
        }
    }
}
