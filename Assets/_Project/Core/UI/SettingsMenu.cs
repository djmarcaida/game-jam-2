using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KnownIssues.Core
{
    /// <summary>
    /// Working placeholder for the Settings overlay. It lists the current room's settings, never pauses
    /// the game, and is fully usable with the keyboard. P1 replaces the look (retro desktop window) and
    /// adds the in-menu lies: inverted toggles, inverted navigation, Reset to Default.
    /// </summary>
    public sealed class SettingsMenu : MonoBehaviour
    {
        static readonly Color PanelColor = new Color(0.75f, 0.75f, 0.75f, 0.94f);
        static readonly Color TrackColor = new Color(0.35f, 0.35f, 0.35f, 1f);
        static readonly Color FillColor = new Color(0.1f, 0.45f, 0.55f, 1f);
        static readonly Color TextColor = new Color(0.05f, 0.05f, 0.05f, 1f);

        [Tooltip("Off in Main.unity, where Room 1's patch note unlocks the menu. On in sandboxes.")]
        [SerializeField] bool startUnlocked = true;
        [SerializeField] Vector2 panelSize = new Vector2(760f, 560f);

        readonly List<GameObject> rows = new List<GameObject>();
        RectTransform panel;
        RectTransform rowsRoot;
        TMP_Text title;
        bool unlocked;

        public bool IsOpen { get; private set; }

        public void Open()
        {
            if (IsOpen || !unlocked || PauseService.IsPaused)
            {
                return;
            }

            IsOpen = true;
            panel.gameObject.SetActive(true);
            Rebuild(RoomController.Current);
            GameEvents.RaiseSettingsMenuToggled(true);
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            panel.gameObject.SetActive(false);
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }

            GameEvents.RaiseSettingsMenuToggled(false);
        }

        void Awake()
        {
            unlocked = startUnlocked;
            BuildShell();
            panel.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            GameEvents.SettingsUnlocked += Unlock;
            GameEvents.RoomEntered += OnRoomEntered;
        }

        void OnDisable()
        {
            GameEvents.SettingsUnlocked -= Unlock;
            GameEvents.RoomEntered -= OnRoomEntered;
        }

        void Update()
        {
            if (!GameInput.ToggleSettings.WasPressedThisFrame())
            {
                return;
            }

            if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        void Unlock() => unlocked = true;

        void OnRoomEntered(RoomController room)
        {
            if (IsOpen)
            {
                Rebuild(room);
            }
        }

        void Rebuild(RoomController room)
        {
            foreach (GameObject row in rows)
            {
                Destroy(row);
            }

            rows.Clear();
            title.text = room == null ? "Settings" : $"Settings    {room.Version}";
            if (room == null || room.SettingCount == 0)
            {
                AddMessageRow("No settings are available here.");
                return;
            }

            Selectable first = null;
            for (int i = 0; i < room.SettingCount; i++)
            {
                Selectable control = AddSettingRow(room, i);
                if (first == null)
                {
                    first = control;
                }
            }

            if (first != null && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(first.gameObject);
            }
        }

        Selectable AddSettingRow(RoomController room, int index)
        {
            SettingBinding binding = room.GetSetting(index);
            RectTransform row = CreateRect($"Row {index}", rowsRoot);
            rows.Add(row.gameObject);
            HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;

            TMP_Text label = CreateText("Label", row, 28f, FontStyles.Normal);
            label.text = binding.Label;
            label.gameObject.AddComponent<LayoutElement>().preferredWidth = 320f;

            int settingIndex = index;
            float raw = room.GetSettingValue(index);
            Action<float> onChange = value => room.ChangeSetting(settingIndex, value);
            Selectable control;
            switch (binding.Control)
            {
                case SettingControl.Slider:
                    control = CreateSlider(row, raw, onChange);
                    break;
                case SettingControl.Toggle:
                    control = CreateToggle(row, raw, onChange);
                    break;
                case SettingControl.Dropdown:
                    control = CreateDropdown(row, binding.Options, raw, onChange);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown control {binding.Control}.");
            }

            LayoutElement size = control.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = 340f;
            size.preferredHeight = 36f;
            return control;
        }

        void AddMessageRow(string message)
        {
            TMP_Text text = CreateText("Message", rowsRoot, 26f, FontStyles.Italic);
            text.text = message;
            rows.Add(text.gameObject);
        }

        void BuildShell()
        {
            var canvasObject = new GameObject("SettingsCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            panel = CreateRect("Panel", canvasObject.transform);
            panel.sizeDelta = panelSize;
            panel.gameObject.AddComponent<Image>().color = PanelColor;
            VerticalLayoutGroup panelLayout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            panelLayout.padding = new RectOffset(28, 28, 24, 24);
            panelLayout.spacing = 14f;
            panelLayout.childControlWidth = true;
            panelLayout.childControlHeight = true;
            panelLayout.childForceExpandWidth = true;
            panelLayout.childForceExpandHeight = false;

            title = CreateText("Title", panel, 36f, FontStyles.Bold);
            title.text = "Settings";

            rowsRoot = CreateRect("Rows", panel);
            VerticalLayoutGroup rowsLayout = rowsRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            rowsLayout.spacing = 10f;
            rowsLayout.childControlWidth = true;
            rowsLayout.childControlHeight = true;
            rowsLayout.childForceExpandWidth = true;
            rowsLayout.childForceExpandHeight = false;
            rowsRoot.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            TMP_Text hint = CreateText("Hint", panel, 20f, FontStyles.Italic);
            hint.text = "Esc or Tab closes this menu. The game keeps running.";
        }

        static RectTransform CreateRect(string objectName, Transform parent)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static TMP_Text CreateText(string objectName, Transform parent, float size, FontStyles style)
        {
            RectTransform rect = CreateRect(objectName, parent);
            TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.fontStyle = style;
            text.color = TextColor;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }

        static Slider CreateSlider(Transform parent, float raw, Action<float> onChange)
        {
            GameObject go = DefaultControls.CreateSlider(new DefaultControls.Resources());
            go.transform.SetParent(parent, false);
            Tint(go.transform, "Background", TrackColor);
            Tint(go.transform, "Fill Area/Fill", FillColor);
            Tint(go.transform, "Handle Slide Area/Handle", Color.white);
            Slider slider = go.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.SetValueWithoutNotify(Mathf.Clamp01(raw));
            slider.onValueChanged.AddListener(value => onChange(value));
            return slider;
        }

        static Toggle CreateToggle(Transform parent, float raw, Action<float> onChange)
        {
            GameObject go = DefaultControls.CreateToggle(new DefaultControls.Resources());
            go.transform.SetParent(parent, false);
            Transform legacyLabel = go.transform.Find("Label");
            if (legacyLabel != null)
            {
                Destroy(legacyLabel.gameObject);
            }

            Tint(go.transform, "Background", Color.white);
            Tint(go.transform, "Background/Checkmark", FillColor);
            Toggle toggle = go.GetComponent<Toggle>();
            toggle.SetIsOnWithoutNotify(raw >= 0.5f);
            toggle.onValueChanged.AddListener(isOn => onChange(isOn ? 1f : 0f));
            return toggle;
        }

        static TMP_Dropdown CreateDropdown(Transform parent, IReadOnlyList<string> options, float raw, Action<float> onChange)
        {
            GameObject go = TMP_DefaultControls.CreateDropdown(new TMP_DefaultControls.Resources());
            go.transform.SetParent(parent, false);
            TMP_Dropdown dropdown = go.GetComponent<TMP_Dropdown>();
            dropdown.ClearOptions();
            dropdown.AddOptions(new List<string>(options));
            dropdown.SetValueWithoutNotify(Mathf.Clamp(Mathf.RoundToInt(raw), 0, Mathf.Max(0, options.Count - 1)));
            dropdown.onValueChanged.AddListener(index => onChange(index));
            return dropdown;
        }

        static void Tint(Transform root, string path, Color color)
        {
            Transform child = root.Find(path);
            if (child != null && child.TryGetComponent(out Image image))
            {
                image.color = color;
            }
        }

        internal void ConfigureStartUnlocked(bool value) => startUnlocked = value;
    }
}
