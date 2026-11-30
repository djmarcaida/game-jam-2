using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KnownIssues.Core
{
    /// <summary>
    /// Retro desktop Settings overlay. Never pauses the game, drives per-room setting bindings,
    /// renders in-menu lies (inverted toggles, inverted keyboard navigation), and hosts Room 5's
    /// Reset to Default confirmshaming dialog.
    /// </summary>
    public sealed class SettingsMenu : MonoBehaviour
    {
        static readonly Color WindowBgColor = new Color(0.76f, 0.76f, 0.75f, 0.98f);
        static readonly Color BevelLightColor = new Color(0.97f, 0.97f, 0.97f, 1f);
        static readonly Color BevelDarkColor = new Color(0.24f, 0.24f, 0.25f, 1f);
        static readonly Color RecessedBgColor = new Color(0.64f, 0.65f, 0.65f, 1f);
        static readonly Color RowNormalColor = new Color(0.79f, 0.79f, 0.78f, 1f);
        static readonly Color RowFocusedColor = new Color(0.86f, 0.91f, 0.96f, 1f);
        static readonly Color DefaultTitleBarColor = new Color(0.11f, 0.36f, 0.48f, 1f);
        static readonly Color ConfirmTitleBarColor = new Color(0.58f, 0.16f, 0.16f, 1f);
        static readonly Color TrackColor = new Color(0.25f, 0.26f, 0.27f, 1f);
        static readonly Color FillColor = new Color(0.12f, 0.47f, 0.56f, 1f);
        static readonly Color TextColor = new Color(0.06f, 0.06f, 0.07f, 1f);
        static readonly Color MutedTextColor = new Color(0.28f, 0.28f, 0.30f, 1f);
        static readonly Color KeepPrimaryColor = new Color(0.12f, 0.42f, 0.64f, 1f);
        static readonly Color ResetMutedColor = new Color(0.68f, 0.68f, 0.68f, 1f);
        static readonly Color ModalBackdropColor = new Color(0.04f, 0.05f, 0.06f, 0.55f);

        static readonly int IsOpenAnimHash = Animator.StringToHash("IsOpen");
        const float CloseHideDelaySeconds = 0.12f;

        [Tooltip("Off in Main.unity, where Room 1's patch note unlocks the menu. On in sandboxes.")]
        [SerializeField] bool startUnlocked = true;
        [SerializeField] Vector2 panelSize = new Vector2(820f, 600f);
        [SerializeField] RuntimeAnimatorController panelAnimatorController;

        readonly List<GameObject> rows = new List<GameObject>();
        readonly List<RowFocusEntry> rowFocusEntries = new List<RowFocusEntry>();
        readonly List<TMP_Dropdown> activeDropdowns = new List<TMP_Dropdown>();

        RectTransform panel;
        CanvasGroup panelCanvasGroup;
        Animator panelAnimator;
        Image titleBarImage;
        TMP_Text titleText;
        RectTransform rowsRoot;
        RectTransform resetBar;
        Button resetToDefaultButton;

        RectTransform confirmDialogBackdrop;
        RectTransform confirmDialogWindow;
        Button keepProgressButton;
        Button confirmResetButton;

        bool unlocked;
        bool closingPending;
        float closeTimer;
        RoomController displayedRoom;

        public bool IsOpen { get; private set; }
        public bool IsConfirmDialogOpen => confirmDialogBackdrop != null && confirmDialogBackdrop.gameObject.activeSelf;

        public void Open()
        {
            if (IsOpen || !unlocked || PauseService.IsPaused)
            {
                return;
            }

            closingPending = false;
            IsOpen = true;
            panel.gameObject.SetActive(true);
            panelCanvasGroup.alpha = 1f;
            panelCanvasGroup.interactable = true;
            panelCanvasGroup.blocksRaycasts = true;
            HideConfirmDialogImmediate();

            if (panelAnimator != null && panelAnimator.runtimeAnimatorController != null)
            {
                panelAnimator.SetBool(IsOpenAnimHash, true);
            }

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
            HideExpandedDropdowns();
            HideConfirmDialogImmediate();
            panelCanvasGroup.interactable = false;
            panelCanvasGroup.blocksRaycasts = false;

            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }

            GameEvents.RaiseSettingsMenuToggled(false);

            bool hasAnimator = panelAnimator != null && panelAnimator.runtimeAnimatorController != null && !PauseService.IsPaused;
            if (hasAnimator)
            {
                panelAnimator.SetBool(IsOpenAnimHash, false);
                closingPending = true;
                closeTimer = CloseHideDelaySeconds;
            }
            else
            {
                closingPending = false;
                panel.gameObject.SetActive(false);
            }
        }

        internal void OpenConfirmResetDialog()
        {
            if (!IsOpen || confirmDialogBackdrop == null)
            {
                return;
            }

            confirmDialogBackdrop.gameObject.SetActive(true);
            WireDialogNavigation(RoomController.Current);

            if (EventSystem.current != null && keepProgressButton != null)
            {
                EventSystem.current.SetSelectedGameObject(keepProgressButton.gameObject);
            }
        }

        internal void CancelReset()
        {
            HideConfirmDialogImmediate();
            if (IsOpen && EventSystem.current != null && resetToDefaultButton != null && resetToDefaultButton.gameObject.activeInHierarchy)
            {
                EventSystem.current.SetSelectedGameObject(resetToDefaultButton.gameObject);
            }
        }

        internal void ConfirmReset()
        {
            HideConfirmDialogImmediate();
            RoomController room = RoomController.Current;
            if (room != null)
            {
                room.ResetToDefaults();
                if (IsOpen)
                {
                    Rebuild(room);
                }
            }
        }

        void Awake()
        {
            unlocked = startUnlocked;
            BuildShell();
            BuildConfirmDialog();
            panel.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            GameEvents.SettingsUnlocked += Unlock;
            GameEvents.RoomEntered += OnRoomEntered;
            GameEvents.RealPauseChanged += OnRealPauseChanged;
        }

        void OnDisable()
        {
            GameEvents.SettingsUnlocked -= Unlock;
            GameEvents.RoomEntered -= OnRoomEntered;
            GameEvents.RealPauseChanged -= OnRealPauseChanged;
        }

        void Update()
        {
            if (closingPending)
            {
                closeTimer -= Time.unscaledDeltaTime;
                if (closeTimer <= 0f)
                {
                    closingPending = false;
                    if (!IsOpen && panel != null)
                    {
                        panel.gameObject.SetActive(false);
                    }
                }
            }

            if (IsOpen)
            {
                if (displayedRoom != RoomController.Current)
                {
                    HideExpandedDropdowns();
                    HideConfirmDialogImmediate();
                    Rebuild(RoomController.Current);
                }

                UpdateRowFocusHighlights();
            }

            if (!GameInput.ToggleSettings.WasPressedThisFrame())
            {
                return;
            }

            if (IsConfirmDialogOpen)
            {
                CancelReset();
                return;
            }

            if (IsOpen && HideExpandedDropdowns())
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
                HideExpandedDropdowns();
                HideConfirmDialogImmediate();
                Rebuild(room);
            }
        }

        void OnRealPauseChanged(bool paused)
        {
            if (paused && IsOpen)
            {
                Close();
            }
        }

        void Rebuild(RoomController room)
        {
            displayedRoom = room;
            foreach (GameObject row in rows)
            {
                Destroy(row);
            }

            rows.Clear();
            rowFocusEntries.Clear();
            activeDropdowns.Clear();

            titleText.text = room == null ? "Settings" : $"Settings  -  {room.Version} ({room.RoomName})";
            Color headerBase = room != null ? room.AccentColor : DefaultTitleBarColor;
            titleBarImage.color = Color.Lerp(headerBase * 0.72f, DefaultTitleBarColor, 0.25f);
            titleBarImage.color = new Color(titleBarImage.color.r, titleBarImage.color.g, titleBarImage.color.b, 1f);

            bool showReset = room != null && room.ShowResetToDefault;
            resetBar.gameObject.SetActive(showReset);

            if (room == null || room.SettingCount == 0)
            {
                AddMessageRow("No configurable settings detected in this module.");
                if (showReset && EventSystem.current != null)
                {
                    EventSystem.current.SetSelectedGameObject(resetToDefaultButton.gameObject);
                }

                return;
            }

            var focusChain = new List<Selectable>(room.SettingCount + 1);
            for (int i = 0; i < room.SettingCount; i++)
            {
                Selectable control = AddSettingRow(room, i);
                focusChain.Add(control);
            }

            if (showReset && resetToDefaultButton != null)
            {
                focusChain.Add(resetToDefaultButton);
            }

            WireVerticalNavigation(focusChain, room.Breaks(ConventionBreak.InvertedMenuNavigation));

            if (focusChain.Count > 0 && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(focusChain[0].gameObject);
            }
        }

        Selectable AddSettingRow(RoomController room, int index)
        {
            SettingBinding binding = room.GetSetting(index);
            RectTransform row = CreateRect($"Row_{index}", rowsRoot);
            rows.Add(row.gameObject);

            Image rowBg = row.gameObject.AddComponent<Image>();
            rowBg.color = RowNormalColor;
            AddThinBorder(row, BevelDarkColor);

            HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(14, 14, 6, 6);
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 52f;

            TMP_Text label = CreateText("Label", row, 22f, FontStyles.Bold, TextColor);
            label.text = binding.Label;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.gameObject.AddComponent<LayoutElement>().preferredWidth = 310f;

            int settingIndex = index;
            float raw = room.GetSettingValue(index);
            Action<float> onChange = value => room.ChangeSetting(settingIndex, value);

            Selectable control;
            switch (binding.Control)
            {
                case SettingControl.Slider:
                    control = CreateRetroSlider(row, raw, onChange);
                    break;
                case SettingControl.Toggle:
                    control = CreateRetroToggle(row, raw, room.Breaks(ConventionBreak.InvertedToggles), onChange);
                    break;
                case SettingControl.Dropdown:
                {
                    TMP_Dropdown dropdown = CreateRetroDropdown(row, binding.Options, raw, onChange);
                    activeDropdowns.Add(dropdown);
                    control = dropdown;
                    break;
                }
                default:
                    throw new InvalidOperationException($"Unknown control {binding.Control}.");
            }

            LayoutElement size = control.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = 370f;
            size.preferredHeight = 36f;

            rowFocusEntries.Add(new RowFocusEntry(rowBg, control.gameObject));
            return control;
        }

        void AddMessageRow(string message)
        {
            TMP_Text text = CreateText("Message", rowsRoot, 22f, FontStyles.Italic, MutedTextColor);
            text.text = message;
            text.alignment = TextAlignmentOptions.Center;
            text.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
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

            panel = CreateRect("SettingsWindow", canvasObject.transform);
            panel.sizeDelta = panelSize;
            panelCanvasGroup = panel.gameObject.AddComponent<CanvasGroup>();
            panelAnimator = panel.gameObject.AddComponent<Animator>();
            panelAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
            if (panelAnimatorController != null)
            {
                panelAnimator.runtimeAnimatorController = panelAnimatorController;
            }

            panel.gameObject.AddComponent<Image>().color = WindowBgColor;
            AddRetroBevel(panel, 3f);

            VerticalLayoutGroup windowLayout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            windowLayout.padding = new RectOffset(10, 10, 10, 10);
            windowLayout.spacing = 10f;
            windowLayout.childControlWidth = true;
            windowLayout.childControlHeight = true;
            windowLayout.childForceExpandWidth = true;
            windowLayout.childForceExpandHeight = false;

            // Title bar
            RectTransform titleBar = CreateRect("TitleBar", panel);
            titleBarImage = titleBar.gameObject.AddComponent<Image>();
            titleBarImage.color = DefaultTitleBarColor;
            titleBar.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;

            HorizontalLayoutGroup titleLayout = titleBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            titleLayout.padding = new RectOffset(12, 8, 6, 6);
            titleLayout.spacing = 8f;
            titleLayout.childAlignment = TextAnchor.MiddleLeft;
            titleLayout.childControlWidth = true;
            titleLayout.childControlHeight = true;
            titleLayout.childForceExpandWidth = false;
            titleLayout.childForceExpandHeight = true;

            titleText = CreateText("TitleText", titleBar, 22f, FontStyles.Bold, Color.white);
            titleText.text = "Settings";
            titleText.alignment = TextAlignmentOptions.MidlineLeft;
            titleText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            Button closeBtn = CreateRetroButton("CloseButton", titleBar, "X", WindowBgColor, TextColor, 18f, FontStyles.Bold);
            closeBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 34f;
            Navigation noNav = closeBtn.navigation;
            noNav.mode = Navigation.Mode.None;
            closeBtn.navigation = noNav;
            closeBtn.onClick.AddListener(Close);

            // Recessed content frame
            RectTransform bodyFrame = CreateRect("BodyFrame", panel);
            bodyFrame.gameObject.AddComponent<Image>().color = RecessedBgColor;
            AddRetroBevel(bodyFrame, 2f, inset: true);
            bodyFrame.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            VerticalLayoutGroup bodyLayout = bodyFrame.gameObject.AddComponent<VerticalLayoutGroup>();
            bodyLayout.padding = new RectOffset(12, 12, 12, 12);
            bodyLayout.spacing = 8f;
            bodyLayout.childControlWidth = true;
            bodyLayout.childControlHeight = true;
            bodyLayout.childForceExpandWidth = true;
            bodyLayout.childForceExpandHeight = false;

            rowsRoot = CreateRect("Rows", bodyFrame);
            VerticalLayoutGroup rowsLayout = rowsRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            rowsLayout.spacing = 8f;
            rowsLayout.childControlWidth = true;
            rowsLayout.childControlHeight = true;
            rowsLayout.childForceExpandWidth = true;
            rowsLayout.childForceExpandHeight = false;
            rowsRoot.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            // Optional Room 5 Reset bar
            resetBar = CreateRect("ResetBar", panel);
            resetBar.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;
            HorizontalLayoutGroup resetLayout = resetBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            resetLayout.padding = new RectOffset(4, 4, 2, 2);
            resetLayout.childAlignment = TextAnchor.MiddleRight;
            resetLayout.childControlWidth = false;
            resetLayout.childControlHeight = true;

            resetToDefaultButton = CreateRetroButton("ResetToDefaultButton", resetBar, "Reset to Default", WindowBgColor, TextColor, 18f, FontStyles.Bold);
            LayoutElement resetBtnSize = resetToDefaultButton.gameObject.AddComponent<LayoutElement>();
            resetBtnSize.preferredWidth = 220f;
            resetBtnSize.preferredHeight = 40f;
            resetToDefaultButton.onClick.AddListener(OpenConfirmResetDialog);
            resetBar.gameObject.SetActive(false);

            // Status bar
            RectTransform statusBar = CreateRect("StatusBar", panel);
            statusBar.gameObject.AddComponent<Image>().color = RecessedBgColor;
            AddThinBorder(statusBar, BevelDarkColor);
            statusBar.gameObject.AddComponent<LayoutElement>().preferredHeight = 30f;

            HorizontalLayoutGroup statusLayout = statusBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            statusLayout.padding = new RectOffset(10, 10, 4, 4);
            statusLayout.childControlWidth = true;
            statusLayout.childControlHeight = true;

            TMP_Text hint = CreateText("Hint", statusBar, 15f, FontStyles.Normal, TextColor);
            hint.text = "Esc / Tab: Close   |   Arrows + Enter: Navigate   |   Simulation stays live";
            hint.alignment = TextAlignmentOptions.MidlineLeft;
        }

        void BuildConfirmDialog()
        {
            Transform canvasTransform = panel.parent;
            confirmDialogBackdrop = CreateRect("ConfirmResetBackdrop", canvasTransform);
            confirmDialogBackdrop.anchorMin = Vector2.zero;
            confirmDialogBackdrop.anchorMax = Vector2.one;
            confirmDialogBackdrop.sizeDelta = Vector2.zero;
            confirmDialogBackdrop.gameObject.AddComponent<Image>().color = ModalBackdropColor;

            confirmDialogWindow = CreateRect("ConfirmResetDialog", confirmDialogBackdrop);
            confirmDialogWindow.sizeDelta = new Vector2(520f, 230f);
            confirmDialogWindow.gameObject.AddComponent<Image>().color = WindowBgColor;
            AddRetroBevel(confirmDialogWindow, 3f);

            VerticalLayoutGroup layout = confirmDialogWindow.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 10, 14);
            layout.spacing = 14f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            // Dialog title bar
            RectTransform header = CreateRect("ConfirmHeader", confirmDialogWindow);
            header.gameObject.AddComponent<Image>().color = ConfirmTitleBarColor;
            header.gameObject.AddComponent<LayoutElement>().preferredHeight = 38f;
            HorizontalLayoutGroup headerLayout = header.gameObject.AddComponent<HorizontalLayoutGroup>();
            headerLayout.padding = new RectOffset(12, 12, 4, 4);
            headerLayout.childControlWidth = true;
            headerLayout.childControlHeight = true;

            TMP_Text headerText = CreateText("ConfirmHeaderText", header, 20f, FontStyles.Bold, Color.white);
            headerText.text = "Confirm Reset";
            headerText.alignment = TextAlignmentOptions.MidlineLeft;

            // Prompt copy
            TMP_Text prompt = CreateText("ConfirmMessage", confirmDialogWindow, 22f, FontStyles.Normal, TextColor);
            prompt.text = "Reset? You will lose all your progress.";
            prompt.textWrappingMode = TextWrappingModes.Normal;
            prompt.alignment = TextAlignmentOptions.Center;
            prompt.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            // Confirmshaming buttons: huge highlighted "Keep my progress", small muted "Reset"
            RectTransform actions = CreateRect("ConfirmActions", confirmDialogWindow);
            actions.gameObject.AddComponent<LayoutElement>().preferredHeight = 58f;
            HorizontalLayoutGroup actionsLayout = actions.gameObject.AddComponent<HorizontalLayoutGroup>();
            actionsLayout.padding = new RectOffset(12, 12, 4, 4);
            actionsLayout.spacing = 24f;
            actionsLayout.childAlignment = TextAnchor.MiddleCenter;
            actionsLayout.childControlWidth = false;
            actionsLayout.childControlHeight = false;

            keepProgressButton = CreateRetroButton("KeepProgressButton", actions, "Keep my progress", KeepPrimaryColor, Color.white, 20f, FontStyles.Bold);
            ((RectTransform)keepProgressButton.transform).sizeDelta = new Vector2(265f, 52f);
            keepProgressButton.onClick.AddListener(CancelReset);

            confirmResetButton = CreateRetroButton("ConfirmResetButton", actions, "Reset", ResetMutedColor, MutedTextColor, 14f, FontStyles.Normal);
            ((RectTransform)confirmResetButton.transform).sizeDelta = new Vector2(105f, 32f);
            confirmResetButton.onClick.AddListener(ConfirmReset);

            confirmDialogBackdrop.gameObject.SetActive(false);
        }

        void HideConfirmDialogImmediate()
        {
            if (confirmDialogBackdrop != null)
            {
                confirmDialogBackdrop.gameObject.SetActive(false);
            }
        }

        bool HideExpandedDropdowns()
        {
            bool hidAny = false;
            for (int i = 0; i < activeDropdowns.Count; i++)
            {
                TMP_Dropdown dropdown = activeDropdowns[i];
                if (dropdown != null && dropdown.IsExpanded)
                {
                    dropdown.Hide();
                    hidAny = true;
                }
            }

            return hidAny;
        }

        void WireDialogNavigation(RoomController room)
        {
            if (keepProgressButton == null || confirmResetButton == null)
            {
                return;
            }

            bool invertNav = room != null && room.Breaks(ConventionBreak.InvertedMenuNavigation);

            Navigation keepNav = keepProgressButton.navigation;
            keepNav.mode = Navigation.Mode.Explicit;
            keepNav.selectOnLeft = confirmResetButton;
            keepNav.selectOnRight = confirmResetButton;
            keepNav.selectOnUp = invertNav ? confirmResetButton : null;
            keepNav.selectOnDown = invertNav ? null : confirmResetButton;
            keepProgressButton.navigation = keepNav;

            Navigation resetNav = confirmResetButton.navigation;
            resetNav.mode = Navigation.Mode.Explicit;
            resetNav.selectOnLeft = keepProgressButton;
            resetNav.selectOnRight = keepProgressButton;
            resetNav.selectOnUp = invertNav ? null : keepProgressButton;
            resetNav.selectOnDown = invertNav ? keepProgressButton : null;
            confirmResetButton.navigation = resetNav;
        }

        void UpdateRowFocusHighlights()
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            for (int i = 0; i < rowFocusEntries.Count; i++)
            {
                RowFocusEntry entry = rowFocusEntries[i];
                if (entry.Background == null)
                {
                    continue;
                }

                bool focused = selected != null && (selected == entry.ControlObject || selected.transform.IsChildOf(entry.ControlObject.transform));
                entry.Background.color = focused ? RowFocusedColor : RowNormalColor;
            }
        }

        static void WireVerticalNavigation(IReadOnlyList<Selectable> selectables, bool invertUpDown)
        {
            int count = selectables.Count;
            if (count == 0)
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                Selectable current = selectables[i];
                Selectable prev = selectables[(i - 1 + count) % count];
                Selectable next = selectables[(i + 1) % count];

                Navigation nav = current.navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnUp = invertUpDown ? next : prev;
                nav.selectOnDown = invertUpDown ? prev : next;
                nav.selectOnLeft = null;
                nav.selectOnRight = null;
                current.navigation = nav;
            }
        }

        static RectTransform CreateRect(string objectName, Transform parent)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static TMP_Text CreateText(string objectName, Transform parent, float size, FontStyles style, Color color)
        {
            RectTransform rect = CreateRect(objectName, parent);
            TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }

        static Button CreateRetroButton(string objectName, Transform parent, string labelText, Color bgColor, Color textColor,
            float fontSize, FontStyles style)
        {
            RectTransform rect = CreateRect(objectName, parent);
            Image bg = rect.gameObject.AddComponent<Image>();
            bg.color = bgColor;
            AddRetroBevel(rect, 2f);

            Button button = rect.gameObject.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            colors.selectedColor = new Color(0.86f, 0.94f, 1f, 1f);
            colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
            button.colors = colors;

            TMP_Text label = CreateText("Text", rect, fontSize, style, textColor);
            label.text = labelText;
            label.alignment = TextAlignmentOptions.Center;
            RectTransform labelRect = (RectTransform)label.transform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.sizeDelta = Vector2.zero;
            return button;
        }

        static Slider CreateRetroSlider(Transform parent, float raw, Action<float> onChange)
        {
            GameObject go = DefaultControls.CreateSlider(new DefaultControls.Resources());
            go.transform.SetParent(parent, false);
            Tint(go.transform, "Background", TrackColor);
            Tint(go.transform, "Fill Area/Fill", FillColor);
            Tint(go.transform, "Handle Slide Area/Handle", WindowBgColor);

            Transform handle = go.transform.Find("Handle Slide Area/Handle");
            if (handle is RectTransform handleRect)
            {
                handleRect.sizeDelta = new Vector2(18f, 0f);
                AddRetroBevel(handleRect, 1.5f);
            }

            Slider slider = go.GetComponent<Slider>();
            ColorBlock colors = slider.colors;
            colors.selectedColor = new Color(0.75f, 0.92f, 1f, 1f);
            colors.highlightedColor = new Color(0.9f, 0.95f, 1f, 1f);
            slider.colors = colors;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.SetValueWithoutNotify(Mathf.Clamp01(raw));
            slider.onValueChanged.AddListener(value => onChange(value));
            return slider;
        }

        static Toggle CreateRetroToggle(Transform parent, float raw, bool invertDisplay, Action<float> onChange)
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

            if (go.transform.Find("Background") is RectTransform boxRect)
            {
                boxRect.anchorMin = new Vector2(0f, 0.5f);
                boxRect.anchorMax = new Vector2(0f, 0.5f);
                boxRect.pivot = new Vector2(0f, 0.5f);
                boxRect.anchoredPosition = new Vector2(0f, 0f);
                boxRect.sizeDelta = new Vector2(28f, 28f);
                AddRetroBevel(boxRect, 2f, inset: true);
            }

            TMP_Text stateLabel = CreateText("StateText", go.transform, 18f, FontStyles.Bold, TextColor);
            RectTransform stateRect = (RectTransform)stateLabel.transform;
            stateRect.anchorMin = new Vector2(0f, 0f);
            stateRect.anchorMax = new Vector2(1f, 1f);
            stateRect.offsetMin = new Vector2(38f, 0f);
            stateRect.offsetMax = Vector2.zero;
            stateLabel.alignment = TextAlignmentOptions.MidlineLeft;

            bool actualOn = raw >= 0.5f;
            bool shownOn = invertDisplay ? !actualOn : actualOn;
            ApplyToggleLabel(stateLabel, shownOn);

            Toggle toggle = go.GetComponent<Toggle>();
            ColorBlock colors = toggle.colors;
            colors.selectedColor = new Color(0.75f, 0.92f, 1f, 1f);
            toggle.colors = colors;
            toggle.SetIsOnWithoutNotify(shownOn);
            toggle.onValueChanged.AddListener(displayedOn =>
            {
                ApplyToggleLabel(stateLabel, displayedOn);
                bool newActualOn = invertDisplay ? !displayedOn : displayedOn;
                onChange(newActualOn ? 1f : 0f);
            });
            return toggle;
        }

        static void ApplyToggleLabel(TMP_Text label, bool shownOn)
        {
            label.text = shownOn ? "ON" : "OFF";
            label.color = shownOn ? FillColor : MutedTextColor;
        }

        static TMP_Dropdown CreateRetroDropdown(Transform parent, IReadOnlyList<string> options, float raw, Action<float> onChange)
        {
            GameObject go = TMP_DefaultControls.CreateDropdown(new TMP_DefaultControls.Resources());
            go.transform.SetParent(parent, false);
            if (go.TryGetComponent(out Image bg))
            {
                bg.color = Color.white;
            }

            if (go.transform is RectTransform rootRect)
            {
                AddRetroBevel(rootRect, 2f, inset: true);
            }

            TMP_Dropdown dropdown = go.GetComponent<TMP_Dropdown>();
            ColorBlock colors = dropdown.colors;
            colors.selectedColor = new Color(0.78f, 0.91f, 1f, 1f);
            dropdown.colors = colors;

            if (dropdown.captionText != null)
            {
                dropdown.captionText.color = TextColor;
                dropdown.captionText.fontSize = 18f;
            }

            if (dropdown.itemText != null)
            {
                dropdown.itemText.color = TextColor;
                dropdown.itemText.fontSize = 18f;
            }

            // Style dropdown arrow as a bevelled retro button with a "v" glyph instead of a blank square.
            Transform arrow = go.transform.Find("Arrow");
            if (arrow is RectTransform arrowRect)
            {
                arrowRect.anchorMin = new Vector2(1f, 0f);
                arrowRect.anchorMax = new Vector2(1f, 1f);
                arrowRect.pivot = new Vector2(1f, 0.5f);
                arrowRect.offsetMin = new Vector2(-30f, 3f);
                arrowRect.offsetMax = new Vector2(-3f, -3f);
                if (arrow.TryGetComponent(out Image arrowImg))
                {
                    arrowImg.color = WindowBgColor;
                }

                AddRetroBevel(arrowRect, 1.5f);
                TMP_Text chevron = CreateText("Chevron", arrowRect, 15f, FontStyles.Bold, TextColor);
                chevron.text = "v";
                chevron.alignment = TextAlignmentOptions.Center;
                RectTransform chevronRect = (RectTransform)chevron.transform;
                chevronRect.anchorMin = Vector2.zero;
                chevronRect.anchorMax = Vector2.one;
                chevronRect.sizeDelta = Vector2.zero;
            }

            // Size template rows generously for 18pt font so multi-option lists (e.g. Room 3 Difficulty/Language) never clip.
            if (dropdown.template != null)
            {
                dropdown.template.sizeDelta = new Vector2(dropdown.template.sizeDelta.x, 160f);
                if (dropdown.template.TryGetComponent(out Image templateImg))
                {
                    templateImg.color = WindowBgColor;
                }

                AddThinBorder(dropdown.template, BevelDarkColor);

                if (dropdown.template.Find("Viewport/Content") is RectTransform contentRect)
                {
                    contentRect.sizeDelta = new Vector2(contentRect.sizeDelta.x, 34f);
                }

                if (dropdown.template.Find("Viewport/Content/Item") is RectTransform itemRect)
                {
                    itemRect.sizeDelta = new Vector2(itemRect.sizeDelta.x, 34f);
                }

                Tint(dropdown.template, "Viewport/Content/Item/Item Background", RowNormalColor);
                Tint(dropdown.template, "Viewport/Content/Item/Item Checkmark", FillColor);
            }

            dropdown.ClearOptions();
            dropdown.AddOptions(new List<string>(options));
            dropdown.SetValueWithoutNotify(Mathf.Clamp(Mathf.RoundToInt(raw), 0, Mathf.Max(0, options.Count - 1)));
            dropdown.onValueChanged.AddListener(index => onChange(index));
            return dropdown;
        }

        static void AddRetroBevel(RectTransform target, float thickness, bool inset = false)
        {
            Color topLeft = inset ? BevelDarkColor : BevelLightColor;
            Color bottomRight = inset ? BevelLightColor : BevelDarkColor;

            CreateEdge("BevelTop", target, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -thickness), Vector2.zero, topLeft);
            CreateEdge("BevelLeft", target, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(thickness, 0f), topLeft);
            CreateEdge("BevelBottom", target, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, thickness), bottomRight);
            CreateEdge("BevelRight", target, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-thickness, 0f), Vector2.zero, bottomRight);
        }

        static void AddThinBorder(RectTransform target, Color color)
        {
            CreateEdge("BorderTop", target, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -1f), Vector2.zero, color);
            CreateEdge("BorderBottom", target, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1f), color);
            CreateEdge("BorderLeft", target, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(1f, 0f), color);
            CreateEdge("BorderRight", target, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-1f, 0f), Vector2.zero, color);
        }

        static void CreateEdge(string edgeName, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            RectTransform edge = CreateRect(edgeName, parent);
            edge.anchorMin = anchorMin;
            edge.anchorMax = anchorMax;
            edge.offsetMin = offsetMin;
            edge.offsetMax = offsetMax;
            Image img = edge.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            edge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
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

        internal void ConfigureAnimator(RuntimeAnimatorController controller)
        {
            panelAnimatorController = controller;
            if (panelAnimator != null)
            {
                panelAnimator.runtimeAnimatorController = controller;
            }
        }

        readonly struct RowFocusEntry
        {
            public RowFocusEntry(Image background, GameObject controlObject)
            {
                Background = background;
                ControlObject = controlObject;
            }

            public Image Background { get; }
            public GameObject ControlObject { get; }
        }
    }
}
