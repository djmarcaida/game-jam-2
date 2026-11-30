
using KnownIssues.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace KnownIssues.UI
{
    /// <summary>
    /// The main menu: Start, Settings and Quit, all usable with the keyboard (arrows and Enter, Esc to go back).
    /// Quit asks "Are you sure?", and its Yes and No buttons swap places when the mouse hovers Yes,
    /// until the menu gives up. The keyboard can always reach Yes.
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        const int MaxSwaps = 3;

        [SerializeField] string gameScene = "Main";

        Button startButton;
        RectTransform settingsWindow;
        RectTransform quitWindow;
        RectTransform launcherWindow;
        RectTransform yesRect;
        RectTransform noRect;
        Button noButton;
        TextMeshProUGUI quitMessage;
        TextMeshProUGUI status;
        Slider volumeSlider;
        int swaps;

        void Awake()
        {
            if (PauseService.IsPaused)
            {
                PauseService.SetPaused(false);
            }

            EnsureEventSystem();
            Canvas canvas = Retro.Canvas("MainMenuCanvas", transform, 0, true);
            RectTransform root = (RectTransform)canvas.transform;
            Retro.Stretch(Retro.Panel("Desktop", root, Retro.Desktop).rectTransform);

            TextMeshProUGUI title = Retro.Label("GameTitle", root, "Working as Intended", 96f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
            Retro.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(1400f, 120f));
            TextMeshProUGUI subtitle = Retro.Label("Subtitle", root, "v1.0 Fresh Install  -  Known issues: none", 30f,
                new Color(0.8f, 0.92f, 0.93f), FontStyles.Italic, TextAlignmentOptions.Center);
            Retro.Place(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -230f), new Vector2(1400f, 44f));

            BuildLauncher(root);
            BuildSettings(root);
            BuildQuitDialog(root);

            status = Retro.Label("Status", root, "", 20f, new Color(1f, 0.85f, 0.6f), FontStyles.Normal, TextAlignmentOptions.Center);
            Retro.Place(status.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1400f, 30f));
        }

        void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            ShowOnly(launcherWindow, startButton.gameObject);
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !launcherWindow.gameObject.activeSelf)
            {
                ShowOnly(launcherWindow, startButton.gameObject);
            }

            // Clicking empty space drops the selection; give keyboard users a way back in.
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null
                && Keyboard.current != null && (Keyboard.current.upArrowKey.wasPressedThisFrame || Keyboard.current.downArrowKey.wasPressedThisFrame))
            {
                EventSystem.current.SetSelectedGameObject(DefaultSelection());
            }
        }

        GameObject DefaultSelection()
        {
            if (settingsWindow.gameObject.activeSelf)
            {
                return volumeSlider.gameObject;
            }

            return quitWindow.gameObject.activeSelf ? noButton.gameObject : startButton.gameObject;
        }

        void BuildLauncher(RectTransform root)
        {
            launcherWindow = Retro.Window("Launcher", root, "Launcher.exe", Retro.TitleBar, out RectTransform body, out _);
            Retro.Place(launcherWindow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(460f, 330f));
            VerticalLayoutGroup layout = body.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 14f;
            layout.padding = new RectOffset(20, 20, 16, 16);
            layout.childForceExpandHeight = true;
            layout.childControlHeight = true;
            layout.childControlWidth = true;

            startButton = Retro.Button("Start", body, "Start", 30f);
            startButton.onClick.AddListener(StartGame);
            Button settings = Retro.Button("Settings", body, "Settings", 30f);
            settings.onClick.AddListener(() => ShowOnly(settingsWindow, volumeSlider.gameObject));
            Button quit = Retro.Button("Quit", body, "Quit", 30f);
            quit.onClick.AddListener(OpenQuitDialog);
        }

        void BuildSettings(RectTransform root)
        {
            settingsWindow = Retro.Window("Settings", root, "Settings", Retro.TitleBar, out RectTransform body, out _);
            Retro.Place(settingsWindow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(620f, 330f));

            TextMeshProUGUI volumeLabel = Retro.Label("VolumeLabel", body, "Master Volume", 24f, Retro.Text, FontStyles.Bold);
            Retro.Place(volumeLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -16f), new Vector2(240f, 36f));
            volumeSlider = DefaultControls.CreateSlider(new DefaultControls.Resources()).GetComponent<Slider>();
            volumeSlider.transform.SetParent(body, false);
            Retro.Place((RectTransform)volumeSlider.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(270f, -24f), new Vector2(300f, 24f));
            volumeSlider.SetValueWithoutNotify(AudioListener.volume);
            volumeSlider.onValueChanged.AddListener(v => AudioListener.volume = v);

            TextMeshProUGUI fullLabel = Retro.Label("FullscreenLabel", body, "Fullscreen", 24f, Retro.Text, FontStyles.Bold);
            Retro.Place(fullLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -86f), new Vector2(240f, 36f));
            Toggle fullscreen = DefaultControls.CreateToggle(new DefaultControls.Resources()).GetComponent<Toggle>();
            fullscreen.transform.SetParent(body, false);
            Transform legacyLabel = fullscreen.transform.Find("Label");
            if (legacyLabel != null)
            {
                Destroy(legacyLabel.gameObject);
            }

            Retro.Place((RectTransform)fullscreen.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(270f, -88f), new Vector2(30f, 30f));
            fullscreen.SetIsOnWithoutNotify(Screen.fullScreen);
            fullscreen.onValueChanged.AddListener(on => Screen.fullScreen = on);

            Button back = Retro.Button("Back", body, "Back");
            Retro.Place((RectTransform)back.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 12f), new Vector2(160f, 50f));
            back.onClick.AddListener(() => ShowOnly(launcherWindow, startButton.gameObject));

            Chain(volumeSlider, fullscreen, back);
        }

        void BuildQuitDialog(RectTransform root)
        {
            quitWindow = Retro.Window("QuitDialog", root, "Quit", Retro.DangerTitleBar, out RectTransform body, out _);
            Retro.Place(quitWindow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(560f, 250f));
            quitMessage = Retro.Label("Message", body, "", 26f, Retro.Text, FontStyles.Normal, TextAlignmentOptions.Center);
            Retro.Place(quitMessage.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(500f, 80f));

            Button yes = Retro.Button("Yes", body, "Yes");
            yesRect = (RectTransform)yes.transform;
            Retro.Place(yesRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-110f, 16f), new Vector2(180f, 54f));
            yes.onClick.AddListener(Quit);
            yes.gameObject.AddComponent<HoverSwap>().Hovered += SwapYesNo;

            noButton = Retro.Button("No", body, "No");
            noRect = (RectTransform)noButton.transform;
            Retro.Place(noRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(110f, 16f), new Vector2(180f, 54f));
            noButton.onClick.AddListener(() => ShowOnly(launcherWindow, startButton.gameObject));
        }

        void OpenQuitDialog()
        {
            swaps = 0;
            quitMessage.text = "Are you sure you want to quit?";
            ShowOnly(quitWindow, noButton.gameObject);
        }

        void SwapYesNo()
        {
            if (swaps >= MaxSwaps)
            {
                return;
            }

            swaps++;
            Vector2 yesPosition = yesRect.anchoredPosition;
            yesRect.anchoredPosition = noRect.anchoredPosition;
            noRect.anchoredPosition = yesPosition;
            quitMessage.text = swaps < MaxSwaps ? "Are you sure you want to quit?" : "Fine.";
        }

        void ShowOnly(RectTransform window, GameObject select)
        {
            launcherWindow.gameObject.SetActive(window == launcherWindow);
            settingsWindow.gameObject.SetActive(window == settingsWindow);
            quitWindow.gameObject.SetActive(window == quitWindow);
            EventSystem.current?.SetSelectedGameObject(select);
        }

        void StartGame()
        {
            if (Application.CanStreamedLevelBeLoaded(gameScene))
            {
                SceneManager.LoadScene(gameScene);
                return;
            }

            status.text = $"Scene '{gameScene}' is not in Build Settings. Run Working as Intended > P3 > Add Main Menu To Build Settings.";
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        static void Chain(params Selectable[] items)
        {
            for (int i = 0; i < items.Length; i++)
            {
                Navigation nav = items[i].navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnUp = i > 0 ? items[i - 1] : items[items.Length - 1];
                nav.selectOnDown = i < items.Length - 1 ? items[i + 1] : items[0];
                // The slider uses left and right for its value.
                nav.selectOnLeft = items[i] is Slider ? null : nav.selectOnUp;
                nav.selectOnRight = items[i] is Slider ? null : nav.selectOnDown;
                items[i].navigation = nav;
            }
        }

        static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null)
            {
                return;
            }

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }
    }
}
