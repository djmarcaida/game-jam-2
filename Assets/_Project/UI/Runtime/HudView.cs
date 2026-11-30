using KnownIssues.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KnownIssues.UI
{
    /// <summary>
    /// Integrity bar and version label. Convention breaks: with InvertedIntegrityBar the bar fills as the
    /// player gets hurt; with SwappedColors green means danger and red means healthy.
    /// </summary>
    public sealed class HudView : MonoBehaviour
    {
        const float BarWidth = 360f;
        const float FillSpeed = 2.5f;
        const float FlashSeconds = 0.25f;

        RectTransform fill;
        Image fillImage;
        Image flash;
        TextMeshProUGUI versionText;
        Image versionAccent;

        float health01 = 1f;
        float shownFill = 1f;
        float flashUntil;
        RoomController room;

        public void Build(GameUI owner)
        {
            RectTransform root = (RectTransform)transform;

            // Integrity: top-left.
            Image frame = Retro.Panel("IntegrityFrame", root, Retro.WindowBg);
            Retro.Place(frame.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(BarWidth + 24f, 64f));
            Retro.Bevel(frame.rectTransform, 2f);

            TextMeshProUGUI label = Retro.Label("Label", frame.rectTransform, "INTEGRITY", 16f, Retro.Text, FontStyles.Bold);
            Retro.Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -4f), new Vector2(BarWidth, 22f));

            Image track = Retro.Panel("Track", frame.rectTransform, Retro.Track);
            Retro.Place(track.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(12f, 10f), new Vector2(BarWidth, 22f));
            Retro.Bevel(track.rectTransform, 2f, inset: true);

            fillImage = Retro.Panel("Fill", track.rectTransform, Retro.Healthy);
            fill = fillImage.rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = new Vector2(2f, 2f);
            fill.offsetMax = new Vector2(-2f, -2f);

            flash = Retro.Panel("Flash", track.rectTransform, new Color(1f, 1f, 1f, 0f));
            Retro.Stretch(flash.rectTransform);

            // Version: top-right.
            Image versionFrame = Retro.Panel("VersionFrame", root, Retro.WindowBg);
            Retro.Place(versionFrame.rectTransform, Vector2.one, Vector2.one, new Vector2(-24f, -24f), new Vector2(330f, 44f));
            Retro.Bevel(versionFrame.rectTransform, 2f);

            versionAccent = Retro.Panel("Accent", versionFrame.rectTransform, Retro.TitleBar);
            Retro.Place(versionAccent.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(10f, 30f));

            versionText = Retro.Label("Version", versionFrame.rectTransform, "Working as Intended", 18f, Retro.Text, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            Retro.Stretch(versionText.rectTransform).offsetMin = new Vector2(24f, 0f);
            versionText.textWrappingMode = TextWrappingModes.NoWrap;

            PlayerIntegrity integrity = FindAnyObjectByType<PlayerIntegrity>();
            if (integrity != null)
            {
                health01 = integrity.Current / integrity.Max;
            }

            shownFill = TargetFill();
            ApplyRoom(RoomController.Current);
        }

        void OnEnable()
        {
            GameEvents.IntegrityChanged += OnIntegrityChanged;
            GameEvents.PlayerDamaged += OnPlayerDamaged;
            GameEvents.RoomEntered += ApplyRoom;
        }

        void OnDisable()
        {
            GameEvents.IntegrityChanged -= OnIntegrityChanged;
            GameEvents.PlayerDamaged -= OnPlayerDamaged;
            GameEvents.RoomEntered -= ApplyRoom;
        }

        void OnIntegrityChanged(float current, float max) => health01 = max > 0f ? Mathf.Clamp01(current / max) : 0f;

        void OnPlayerDamaged(float amount, Vector3 source) => flashUntil = Time.unscaledTime + FlashSeconds;

        void ApplyRoom(RoomController entered)
        {
            room = entered;
            if (versionText == null)
            {
                return;
            }

            if (room == null)
            {
                versionText.text = "Working as Intended";
                return;
            }

            versionText.text = $"{room.Version}  {room.RoomName}";
            versionAccent.color = room.AccentColor;
        }

        bool Breaks(ConventionBreak convention) => room != null && room.Breaks(convention);

        float TargetFill() => Breaks(ConventionBreak.InvertedIntegrityBar) ? 1f - health01 : health01;

        void Update()
        {
            if (fill == null)
            {
                return;
            }

            if (room != RoomController.Current)
            {
                ApplyRoom(RoomController.Current);
            }

            shownFill = Mathf.MoveTowards(shownFill, TargetFill(), FillSpeed * Time.unscaledDeltaTime);
            fill.anchorMax = new Vector2(shownFill, 1f);

            // Normal: green when healthy, red when hurt. Swapped: green means danger.
            Color healthy = Breaks(ConventionBreak.SwappedColors) ? Retro.Danger : Retro.Healthy;
            Color hurt = Breaks(ConventionBreak.SwappedColors) ? Retro.Healthy : Retro.Danger;
            fillImage.color = Color.Lerp(hurt, healthy, health01);

            float flashAlpha = Mathf.Clamp01((flashUntil - Time.unscaledTime) / FlashSeconds) * 0.8f;
            flash.color = new Color(1f, 1f, 1f, flashAlpha);
        }
    }
}
