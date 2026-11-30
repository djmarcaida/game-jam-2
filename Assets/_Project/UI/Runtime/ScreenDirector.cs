using System.Collections.Generic;
using KnownIssues.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace KnownIssues.UI
{
    /// <summary>
    /// Shows fake screens on <see cref="GameEvents.FakeScreenRequested"/> and the real end screen on
    /// <see cref="GameEvents.LevelCompleted"/>.
    /// Fake: never pauses, no chime, glitch edges, closes itself after a timeout.
    /// Real: pauses through PauseService (P4 muffles the mixer), plays the chime, no glitches.
    /// </summary>
    public sealed class ScreenDirector : MonoBehaviour
    {
        readonly Dictionary<FakeScreenType, SystemScreen> screens = new Dictionary<FakeScreenType, SystemScreen>();

        GameUI owner;
        SystemScreen current;
        float hideAt;
        float nextGlitch;
        GameObject glitchInstance;

        public void Build(GameUI gameUI)
        {
            owner = gameUI;
            foreach (FakeScreenType type in new[] { FakeScreenType.Pause, FakeScreenType.GameOver, FakeScreenType.Loading, FakeScreenType.Victory })
            {
                SystemScreen screen = SystemScreen.Create(type, transform, owner.ScreenController);
                screen.PrimaryPressed += OnPrimary;
                screen.SecondaryPressed += OnSecondary;
                screens[type] = screen;
            }
        }

        void OnEnable()
        {
            GameEvents.FakeScreenRequested += ShowFake;
            GameEvents.LevelCompleted += ShowRealEnd;
            GameEvents.PlayerRespawned += OnPlayerRespawned;
            GameEvents.RoomEntered += OnRoomEntered;
        }

        void OnDisable()
        {
            GameEvents.FakeScreenRequested -= ShowFake;
            GameEvents.LevelCompleted -= ShowRealEnd;
            GameEvents.PlayerRespawned -= OnPlayerRespawned;
            GameEvents.RoomEntered -= OnRoomEntered;
        }

        void OnPlayerRespawned()
        {
            if (current != null && !current.IsReal)
            {
                CloseFake();
            }
        }

        void OnRoomEntered(RoomController _)
        {
            if (current != null && !current.IsReal)
            {
                CloseFake();
            }
        }

        /// <summary>Shows a fake screen. The world keeps running underneath.</summary>
        public void ShowFake(FakeScreenType type)
        {
            if (owner == null || PauseService.IsPaused || (current != null && current.IsReal))
            {
                return;
            }

            if (current != null && current.Type != type)
            {
                current.Hide();
            }

            current = screens[type];
            current.Show(false);
            hideAt = Time.unscaledTime + owner.FakeSeconds(type);
            nextGlitch = Time.unscaledTime + Random.Range(0.6f, 1.4f);
            Select(current);
            SpawnGlitchPrefab();
        }

        void ShowRealEnd()
        {
            if (current != null)
            {
                current.Hide();
            }

            DestroyGlitchPrefab();
            current = screens[FakeScreenType.Victory];
            PauseService.SetPaused(true);
            GameUI.ReleaseCursor();
            current.Show(true);
            Select(current);
        }

        void Update()
        {
            if (current == null || !current.IsVisible || current.IsReal)
            {
                return;
            }

            if (Time.unscaledTime >= hideAt)
            {
                CloseFake();
                return;
            }

            if (Time.unscaledTime >= nextGlitch)
            {
                current.Glitch();
                nextGlitch = Time.unscaledTime + Random.Range(1.2f, 2.8f);
            }
        }

        void CloseFake()
        {
            if (current == null)
            {
                return;
            }

            if (EventSystem.current != null && current.Primary != null
                && EventSystem.current.currentSelectedGameObject == current.Primary.gameObject)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }

            current.Hide();
            current = null;
            DestroyGlitchPrefab();
        }

        void OnPrimary(SystemScreen screen)
        {
            if (screen.IsReal)
            {
                ReturnToMainMenu();
                return;
            }

            switch (screen.Type)
            {
                case FakeScreenType.GameOver:
                    // The trap: Retry really does send you back to the start of the room.
                    CloseFake();
                    PlayerIntegrity integrity = FindAnyObjectByType<PlayerIntegrity>();
                    if (integrity != null)
                    {
                        integrity.RespawnAtCheckpoint();
                    }

                    break;
                case FakeScreenType.Victory:
                    Toasts.Show("Returning to main menu... estimated time: 4 years.");
                    screen.Glitch();
                    break;
                default:
                    CloseFake();
                    break;
            }
        }

        void OnSecondary(SystemScreen screen)
        {
            Toasts.Show("Quit is not available while the game is paused.");
            screen.Glitch();
        }

        void ReturnToMainMenu()
        {
            PauseService.SetPaused(false);
            string menu = owner.MainMenuScene;
            if (!string.IsNullOrEmpty(menu) && Application.CanStreamedLevelBeLoaded(menu))
            {
                SceneManager.LoadScene(menu);
            }
            else if (SceneManager.GetActiveScene().buildIndex >= 0)
            {
                Debug.LogWarning($"[GameUI] Scene '{menu}' is not in Build Settings. Reloading the current scene instead.");
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
            else
            {
                Debug.LogWarning($"[GameUI] Scene '{menu}' is not in Build Settings and this scene cannot be reloaded. Run Working as Intended > P3 > Add Main Menu To Build Settings.");
                CloseReal();
            }
        }

        void CloseReal()
        {
            if (current != null)
            {
                current.Hide();
                current = null;
            }

            owner.RestoreCursor();
        }

        static void Select(SystemScreen screen)
        {
            if (EventSystem.current != null && screen.Primary != null)
            {
                EventSystem.current.SetSelectedGameObject(screen.Primary.gameObject);
            }
        }

        void SpawnGlitchPrefab()
        {
            if (glitchInstance != null || owner.GlitchEdgePrefab == null)
            {
                return;
            }

            Camera view = PlayerMotor.Active != null ? PlayerMotor.Active.Camera : Camera.main;
            if (view == null)
            {
                return;
            }

            glitchInstance = Instantiate(owner.GlitchEdgePrefab, view.transform);
            glitchInstance.transform.localPosition = new Vector3(0f, 0f, view.nearClipPlane + 0.5f);
            glitchInstance.transform.localRotation = Quaternion.identity;
        }

        void DestroyGlitchPrefab()
        {
            if (glitchInstance != null)
            {
                Destroy(glitchInstance);
                glitchInstance = null;
            }
        }
    }
}
