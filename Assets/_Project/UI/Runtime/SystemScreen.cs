using System;
using KnownIssues.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KnownIssues.UI
{
    /// <summary>
    /// One full-screen system screen: Pause, Game Over, Loading or Victory. The same instance is used for
    /// fake and real versions so they look identical; only the rules of the lies tell them apart
    /// (real: world frozen, muffled audio, chime; fake: world running, glitch edges).
    /// </summary>
    public sealed class SystemScreen : MonoBehaviour
    {
        const float LoadingStallAt = 0.99f;

        PanelAnimator panel;
        GlitchEdges glitch;
        Button primary;
        TextMeshProUGUI primaryLabel;
        RectTransform loadingFill;
        RectTransform credits;
        float shownAt;

        public FakeScreenType Type { get; private set; }
        public bool IsVisible => panel != null && panel.IsVisible;
        public bool IsReal { get; private set; }
        public Button Primary => primary;

        /// <summary>Raised when the main button (Resume, Retry, Return) is pressed.</summary>
        public event Action<SystemScreen> PrimaryPressed;

        /// <summary>Raised when the secondary button (Quit on the pause screen) is pressed.</summary>
        public event Action<SystemScreen> SecondaryPressed;

        public static SystemScreen Create(FakeScreenType type, Transform parent, RuntimeAnimatorController controller)
        {
            RectTransform root = Retro.Stretch(Retro.Rect($"Screen_{type}", parent));
            Retro.Group(root.gameObject, 0f);
            SystemScreen screen = root.gameObject.AddComponent<SystemScreen>();
            screen.Type = type;
            screen.BuildLayout(root);

            RectTransform glitchRect = Retro.Rect("GlitchEdges", root);
            screen.glitch = glitchRect.gameObject.AddComponent<GlitchEdges>();
            screen.glitch.Build();
            glitchRect.gameObject.SetActive(false);

            screen.panel = root.gameObject.AddComponent<PanelAnimator>();
            screen.panel.Init(controller);
            return screen;
        }

        public void Show(bool real)
        {
            IsReal = real;
            shownAt = Time.unscaledTime;
            glitch.gameObject.SetActive(!real);
            if (loadingFill != null)
            {
                loadingFill.anchorMax = new Vector2(0f, 1f);
            }

            if (credits != null)
            {
                credits.anchoredPosition = Vector2.zero;
            }

            if (primaryLabel != null && Type == FakeScreenType.Victory)
            {
                primaryLabel.text = "Return to main menu";
            }

            panel.Show();
        }

        public void Hide() => panel.Hide();

        public void Glitch() => panel.Glitch();

        void Update()
        {
            if (!IsVisible)
            {
                return;
            }

            float t = Time.unscaledTime - shownAt;
            if (loadingFill != null)
            {
                // Fast start, then a stall just short of done: the classic lying progress bar.
                float progress = Mathf.Min(LoadingStallAt, 1f - Mathf.Exp(-t * 0.9f));
                loadingFill.anchorMax = new Vector2(progress, 1f);
            }

            if (credits != null)
            {
                credits.anchoredPosition = new Vector2(0f, Mathf.Repeat(t * 45f, credits.sizeDelta.y + 300f));
            }
        }

        void BuildLayout(RectTransform root)
        {
            switch (Type)
            {
                case FakeScreenType.Pause:
                    BuildPause(root);
                    break;
                case FakeScreenType.GameOver:
                    BuildGameOver(root);
                    break;
                case FakeScreenType.Loading:
                    BuildLoading(root);
                    break;
                default:
                    BuildVictory(root);
                    break;
            }
        }

        void BuildPause(RectTransform root)
        {
            Backdrop(root, new Color(0f, 0f, 0f, 0.5f));
            RectTransform body = CenteredWindow(root, "Paused", Retro.TitleBar, new Vector2(620f, 380f));
            Heading(body, "PAUSED", 76f, Retro.Text, 40f);
            TextMeshProUGUI sub = Retro.Label("Sub", body, "The game is paused. Nothing can happen to you.", 20f, Retro.MutedText,
                FontStyles.Italic, TextAlignmentOptions.Center);
            Retro.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(560f, 30f));

            primary = Retro.Button("Resume", body, "Resume");
            Retro.Place((RectTransform)primary.transform, new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(-10f, 18f), new Vector2(220f, 56f));
            primary.onClick.AddListener(() => PrimaryPressed?.Invoke(this));

            Button quit = Retro.Button("Quit", body, "Quit to desktop");
            Retro.Place((RectTransform)quit.transform, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(10f, 18f), new Vector2(220f, 56f));
            quit.onClick.AddListener(() => SecondaryPressed?.Invoke(this));
        }

        void BuildGameOver(RectTransform root)
        {
            Backdrop(root, new Color(0.25f, 0f, 0f, 0.45f));
            RectTransform body = CenteredWindow(root, "Fatal error", Retro.DangerTitleBar, new Vector2(680f, 380f));
            Heading(body, "GAME OVER", 88f, Retro.DangerTitleBar, 30f);
            TextMeshProUGUI sub = Retro.Label("Sub", body, "Integrity lost. Your progress could not be saved.", 20f, Retro.MutedText,
                FontStyles.Italic, TextAlignmentOptions.Center);
            Retro.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(620f, 30f));

            primary = Retro.Button("Retry", body, "Retry?", 30f);
            Retro.Place((RectTransform)primary.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(260f, 64f));
            primary.onClick.AddListener(() => PrimaryPressed?.Invoke(this));
        }

        void BuildLoading(RectTransform root)
        {
            Backdrop(root, new Color(0.02f, 0.03f, 0.04f, 0.94f));
            RectTransform window = Retro.Rect("Window", root);
            Retro.Place(window, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 260f));

            TextMeshProUGUI title = Retro.Label("Title", window, "Loading v1.4...", 52f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
            Retro.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(760f, 70f));

            Image track = Retro.Panel("Track", window, Retro.Track);
            Retro.Place(track.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 34f));
            Retro.Bevel(track.rectTransform, 2f, inset: true);
            Image fillImage = Retro.Panel("Fill", track.rectTransform, Retro.TitleBar);
            loadingFill = fillImage.rectTransform;
            loadingFill.anchorMin = Vector2.zero;
            loadingFill.anchorMax = new Vector2(0f, 1f);
            loadingFill.offsetMin = new Vector2(3f, 3f);
            loadingFill.offsetMax = new Vector2(-3f, -3f);

            TextMeshProUGUI tip = Retro.Label("Tip", window, "Tip: nothing can move while the game is loading.", 22f,
                new Color(0.75f, 0.78f, 0.8f), FontStyles.Italic, TextAlignmentOptions.Center);
            Retro.Place(tip.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(760f, 40f));
        }

        void BuildVictory(RectTransform root)
        {
            Backdrop(root, new Color(0f, 0f, 0f, 0.65f));
            RectTransform body = CenteredWindow(root, "Congratulations", Retro.TitleBar, new Vector2(760f, 620f));
            Heading(body, "YOU WIN", 84f, Retro.TitleBar, 10f);
            TextMeshProUGUI thanks = Retro.Label("Thanks", body, "Thanks for playing!", 28f, Retro.Text, FontStyles.Bold, TextAlignmentOptions.Center);
            Retro.Place(thanks.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(700f, 40f));

            Image well = Retro.Panel("CreditsWell", body, new Color(0.97f, 0.97f, 0.95f, 1f));
            Retro.Place(well.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -164f), new Vector2(700f, 290f));
            Retro.Bevel(well.rectTransform, 2f, inset: true);
            well.gameObject.AddComponent<RectMask2D>();
            TextMeshProUGUI creditsText = Retro.Label("Credits", well.rectTransform,
                "WORKING AS INTENDED\nGame Jam 2: Adversarial Interfaces\n\nCore and integration\nDuncan Joseph Marcaida\n\nBots and navigation\nElkan Ainer La Madrid\n\n" +
                "Interface, screens and patch notes\nAndrea Neli Bayos\n\nAudio, particles and deck\nAaron James Gonzales\n\nKnown issues\nNone\n\nThank you for your patience.",
                22f, Retro.Text, FontStyles.Normal, TextAlignmentOptions.Top);
            credits = creditsText.rectTransform;
            // Starts just below the well and rolls upward through it.
            credits.anchorMin = Vector2.zero;
            credits.anchorMax = new Vector2(1f, 0f);
            credits.pivot = new Vector2(0.5f, 1f);
            credits.sizeDelta = new Vector2(0f, 560f);

            primary = Retro.Button("Return", body, "Return to main menu");
            Retro.Place((RectTransform)primary.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(340f, 56f));
            primaryLabel = primary.GetComponentInChildren<TextMeshProUGUI>();
            primary.onClick.AddListener(() => PrimaryPressed?.Invoke(this));
        }

        static void Backdrop(RectTransform root, Color color)
        {
            Image backdrop = Retro.Panel("Backdrop", root, color, true);
            Retro.Stretch(backdrop.rectTransform);
        }

        static RectTransform CenteredWindow(RectTransform root, string title, Color titleColor, Vector2 size)
        {
            RectTransform window = Retro.Window("Window", root, title, titleColor, out RectTransform body, out _);
            Retro.Place(window, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            return body;
        }

        static void Heading(RectTransform body, string text, float size, Color color, float top)
        {
            TextMeshProUGUI heading = Retro.Label("Heading", body, text, size, color, FontStyles.Bold, TextAlignmentOptions.Center);
            Retro.Place(heading.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -top), new Vector2(640f, size * 1.2f));
            heading.textWrappingMode = TextWrappingModes.NoWrap;
        }
    }
}
