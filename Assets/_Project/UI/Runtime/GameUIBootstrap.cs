using KnownIssues.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KnownIssues.UI
{
    /// <summary>
    /// Spawns <see cref="GameUI"/> in every scene that has a player and no GameUI yet, from
    /// Resources/GameUI.prefab when it exists. This keeps Main.unity and the sandboxes untouched:
    /// the HUD simply appears whenever a player does.
    /// </summary>
    static class GameUIBootstrap
    {
        const string PrefabPath = "GameUI";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureGameUI();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureGameUI();

        static void EnsureGameUI()
        {
            if (Object.FindAnyObjectByType<GameUI>() != null || Object.FindAnyObjectByType<PlayerMotor>() == null)
            {
                return;
            }

            GameUI prefab = Resources.Load<GameUI>(PrefabPath);
            GameUI ui = prefab != null ? Object.Instantiate(prefab) : new GameObject().AddComponent<GameUI>();
            ui.name = "GameUI";
        }
    }
}
