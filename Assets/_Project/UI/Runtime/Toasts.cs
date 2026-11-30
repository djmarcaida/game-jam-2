using System.Collections.Generic;
using KnownIssues.Core;
using TMPro;
using UnityEngine;

namespace KnownIssues.UI
{
    /// <summary>
    /// Toast notifications. Any package can call <c>Toasts.Show("...")</c> without a reference to the HUD.
    /// The toasts are the interface's own excuses, so most of them lie.
    /// </summary>
    public static class Toasts
    {
        internal static readonly Queue<string> Pending = new Queue<string>();

        public static void Show(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            Pending.Enqueue(message);
            while (Pending.Count > 8)
            {
                Pending.Dequeue();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => Pending.Clear();
    }

    /// <summary>Shows queued toasts sliding in at the bottom right, and raises the built-in ones.</summary>
    public sealed class ToastStack : MonoBehaviour
    {
        const int MaxVisible = 3;
        const float Lifetime = 3.6f;
        const float Spacing = 96f;
        const float GapBetweenToasts = 0.6f;
        const float DamageToastCooldown = 6f;

        readonly List<Entry> live = new List<Entry>();
        GameUI owner;
        RectTransform root;
        float nextAllowed;
        float nextDamageToast;

        public void Build(GameUI gameUI)
        {
            owner = gameUI;
            root = Retro.Rect("Stack", transform);
            Retro.Place(root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 24f), new Vector2(440f, 320f));
        }

        void OnEnable()
        {
            GameEvents.RoomEntered += OnRoomEntered;
            GameEvents.PlayerRespawned += OnRespawned;
            GameEvents.PlayerDamaged += OnDamaged;
            GameEvents.SettingsUnlocked += OnSettingsUnlocked;
            GameEvents.ToastRequested += Toasts.Show;
        }

        void OnDisable()
        {
            GameEvents.RoomEntered -= OnRoomEntered;
            GameEvents.PlayerRespawned -= OnRespawned;
            GameEvents.PlayerDamaged -= OnDamaged;
            GameEvents.SettingsUnlocked -= OnSettingsUnlocked;
            GameEvents.ToastRequested -= Toasts.Show;
        }

        // "Everything is working as intended." is each room's own line now: RoomController raises it through
        // GameEvents.ToastRequested on the first setting change.
        void OnRoomEntered(RoomController room)
        {
            Toasts.Show($"Update installed: {room.Version} {room.RoomName}");
        }

        void OnRespawned() => Toasts.Show("Recovered from an unexpected success.");

        void OnSettingsUnlocked() => Toasts.Show("Settings enabled. Press Esc or Tab.");

        void OnDamaged(float amount, Vector3 source)
        {
            if (Time.unscaledTime < nextDamageToast)
            {
                return;
            }

            nextDamageToast = Time.unscaledTime + DamageToastCooldown;
            Toasts.Show("Integrity check passed. No problems found.");
        }

        void Update()
        {
            if (root == null)
            {
                return;
            }

            for (int i = live.Count - 1; i >= 0; i--)
            {
                Entry entry = live[i];
                if (!entry.Closing && Time.unscaledTime >= entry.HideAt)
                {
                    entry.Closing = true;
                    entry.Panel.Hide();
                }

                if (entry.Closing && Time.unscaledTime >= entry.HideAt + 0.6f)
                {
                    Destroy(entry.Panel.gameObject);
                    live.RemoveAt(i);
                }
            }

            if (Toasts.Pending.Count > 0 && live.Count < MaxVisible && Time.unscaledTime >= nextAllowed && !PauseService.IsPaused)
            {
                Spawn(Toasts.Pending.Dequeue());
                nextAllowed = Time.unscaledTime + GapBetweenToasts;
            }

            for (int i = 0; i < live.Count; i++)
            {
                RectTransform rect = (RectTransform)live[i].Panel.transform;
                Vector2 target = new Vector2(0f, (live.Count - 1 - i) * Spacing);
                rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition, target, 12f * Time.unscaledDeltaTime);
            }
        }

        void Spawn(string message)
        {
            RectTransform slot = Retro.Rect("Toast", root);
            Retro.Place(slot, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0f, live.Count * Spacing), new Vector2(440f, 84f));
            Retro.Group(slot.gameObject, 0f);

            RectTransform window = Retro.Window("Window", slot, "System notice", Retro.TitleBar, out RectTransform body, out _, 24f);
            Retro.Stretch(window);
            TextMeshProUGUI text = Retro.Label("Message", body, message, 18f, Retro.Text);
            Retro.Stretch(text.rectTransform);
            text.alignment = TextAlignmentOptions.MidlineLeft;

            PanelAnimator panel = slot.gameObject.AddComponent<PanelAnimator>();
            panel.Init(owner.ToastController);
            panel.Show();
            live.Add(new Entry { Panel = panel, HideAt = Time.unscaledTime + Lifetime });
        }

        sealed class Entry
        {
            public PanelAnimator Panel;
            public float HideAt;
            public bool Closing;
        }
    }
}
