using System.Collections.Generic;
using System.Text;
using KnownIssues.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KnownIssues.UI
{
    /// <summary>
    /// The patch-note card. Reading it is a REAL system screen: it pauses through PauseService (so P4's
    /// mixer muffles the world) and plays the chime. "Changes" may lie; "Known issues" never does.
    /// Closes with E, Esc, Enter or the OK button.
    /// </summary>
    public sealed class PatchNoteCardView : MonoBehaviour
    {
        GameUI owner;
        PanelAnimator panel;
        TextMeshProUGUI titleText;
        TextMeshProUGUI changesText;
        TextMeshProUGUI issuesText;
        Button okButton;
        int openedFrame = -1;

        public bool IsOpen => panel != null && panel.IsVisible;

        public void Build(GameUI gameUI)
        {
            owner = gameUI;
            RectTransform root = Retro.Stretch(Retro.Rect("CardRoot", transform));
            Retro.Group(root.gameObject, 0f);
            Image dim = Retro.Panel("Backdrop", root, new Color(0f, 0f, 0f, 0.55f), true);
            Retro.Stretch(dim.rectTransform);

            RectTransform window = Retro.Window("Window", root, "Patch notes", Retro.TitleBar, out RectTransform body, out titleText);
            Retro.Place(window, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 600f));

            TextMeshProUGUI changesHeader = Retro.Label("ChangesHeader", body, "Changes", 26f, Retro.Text, FontStyles.Bold);
            Retro.Place(changesHeader.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f, -4f), new Vector2(760f, 34f));
            changesText = Section("Changes", body, -40f);

            TextMeshProUGUI issuesHeader = Retro.Label("KnownIssuesHeader", body, "Known issues", 26f, Retro.Text, FontStyles.Bold);
            Retro.Place(issuesHeader.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f, -236f), new Vector2(760f, 34f));
            issuesText = Section("KnownIssues", body, -272f);

            okButton = Retro.Button("OK", body, "OK");
            Retro.Place((RectTransform)okButton.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-8f, 6f), new Vector2(140f, 48f));
            okButton.onClick.AddListener(Close);

            TextMeshProUGUI hint = Retro.Label("Hint", body, "Press E, Enter or Esc to close", 16f, Retro.MutedText);
            Retro.Place(hint.rectTransform, Vector2.zero, Vector2.zero, new Vector2(8f, 16f), new Vector2(420f, 24f));

            panel = root.gameObject.AddComponent<PanelAnimator>();
            panel.Init(owner.CardController);
        }

        static TextMeshProUGUI Section(string name, RectTransform body, float top)
        {
            Image well = Retro.Panel(name + "Well", body, new Color(0.97f, 0.97f, 0.95f, 1f));
            Retro.Place(well.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f, top), new Vector2(776f, 180f));
            Retro.Bevel(well.rectTransform, 2f, inset: true);
            TextMeshProUGUI text = Retro.Label(name + "Text", well.rectTransform, "", 21f, Retro.Text);
            Retro.Stretch(text.rectTransform, 12f);
            text.alignment = TextAlignmentOptions.TopLeft;
            return text;
        }

        void OnEnable() => GameEvents.PatchNoteOpened += Open;

        void OnDisable() => GameEvents.PatchNoteOpened -= Open;

        void Open(PatchNote note)
        {
            if (note == null || panel == null || IsOpen || PauseService.IsPaused)
            {
                return;
            }

            titleText.text = $"Patch notes  {note.Version} {note.Title}";
            changesText.text = Bullets(note.Changes, "No changes.");
            issuesText.text = Bullets(note.KnownIssues, "None.");

            openedFrame = Time.frameCount;
            PauseService.SetPaused(true);
            owner.PlayRealChime();
            GameUI.ReleaseCursor();
            panel.Show();
            EventSystem.current?.SetSelectedGameObject(okButton.gameObject);
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            panel.Hide();
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == okButton.gameObject)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }

            PauseService.SetPaused(false);
            owner.RestoreCursor();
        }

        // LateUpdate so the Settings menu sees the pause on the same Esc press and does not open.
        void LateUpdate()
        {
            if (!IsOpen || Time.frameCount == openedFrame)
            {
                return;
            }

            if (GameInput.Interact.WasPressedThisFrame() || GameInput.ToggleSettings.WasPressedThisFrame())
            {
                Close();
            }
        }

        static string Bullets(IReadOnlyList<string> lines, string empty)
        {
            if (lines == null || lines.Count == 0)
            {
                return empty;
            }

            var builder = new StringBuilder();
            foreach (string line in lines)
            {
                builder.Append("- ").AppendLine(line);
            }

            return builder.ToString();
        }
    }
}
