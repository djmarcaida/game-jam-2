using System;
using System.Collections.Generic;
using UnityEngine;

namespace KnownIssues.Core
{
    /// <summary>
    /// The root of every room prefab. Owns the room's version, patch note, convention breaks, respawn
    /// point and settings list, and remembers the current value of each setting.
    /// Needs a trigger BoxCollider that covers the room.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class RoomController : MonoBehaviour
    {
        /// <summary>The room the player is in. Null before the player enters any room.</summary>
        public static RoomController Current { get; private set; }

        [SerializeField] string version = "v1.0";
        [SerializeField] string roomName = "Untitled";
        [SerializeField] Color accentColor = new Color(0.16f, 0.62f, 0.62f);
        [SerializeField] PatchNote patchNote = new PatchNote();
        [SerializeField] ConventionBreak conventionBreaks = ConventionBreak.None;
        [SerializeField] Transform respawnPoint;
        [SerializeField] List<SettingBinding> settings = new List<SettingBinding>();

        [Tooltip("Shows the Reset to Default button in the Settings menu (Room 5).")]
        [SerializeField] bool showResetToDefault;

        [Tooltip("Optional knob driven to 1 with feedback when Reset to Default is confirmed (e.g. Room 5 exit door).")]
        [SerializeField] SettingKnob resetTriggerKnob;

        [Tooltip("Optional toast shown once on the first setting change in this room.")]
        [SerializeField] string firstSettingToast = "";

        float[] rawValues = Array.Empty<float>();
        bool firstSettingToastShown;
        Vector3 lastStayPlayerPos;
        bool hasLastStayPos;

        public string Version => version;
        public string RoomName => roomName;
        public Color AccentColor => accentColor;
        public PatchNote PatchNote => patchNote;
        public ConventionBreak ConventionBreaks => conventionBreaks;
        public Transform RespawnPoint => respawnPoint != null ? respawnPoint : transform;
        public int SettingCount => settings.Count;
        public bool ShowResetToDefault => showResetToDefault;
        public SettingKnob ResetTriggerKnob => resetTriggerKnob;
        public float RoomLength => TryGetComponent(out BoxCollider bounds) ? bounds.size.z : 18f;

        /// <summary>True when this room breaks the given convention.</summary>
        public bool Breaks(ConventionBreak convention) =>
            convention != ConventionBreak.None && (conventionBreaks & convention) == convention;

        public SettingBinding GetSetting(int index) => settings[CheckIndex(index)];

        /// <summary>The current raw value of a setting (slider 0..1, toggle 0/1, dropdown index).</summary>
        public float GetSettingValue(int index) => rawValues[CheckIndex(index)];

        /// <summary>Called by the Settings menu when the player changes a setting.</summary>
        public void ChangeSetting(int index, float raw)
        {
            CheckIndex(index);
            settings[index].Apply(raw, true);
            rawValues[index] = raw;

            if (!firstSettingToastShown && !string.IsNullOrWhiteSpace(firstSettingToast))
            {
                firstSettingToastShown = true;
                GameEvents.RaiseToastRequested(firstSettingToast);
            }
        }

        /// <summary>Puts every setting back to its default, with feedback, and fires any reset trigger knob.</summary>
        public void ResetToDefaults()
        {
            for (int i = 0; i < settings.Count; i++)
            {
                ChangeSetting(i, settings[i].DefaultRaw);
            }

            if (resetTriggerKnob != null)
            {
                resetTriggerKnob.Set(1f);
            }
        }

        /// <summary>Makes this the current room. Called by the trigger; call it directly to start in a room.</summary>
        public void Enter()
        {
            if (Current == this)
            {
                return;
            }

            Current = this;
            PlayerMotor.Active?.ResetKnobsToDefaults();
            ApplyCurrentValues(true);
            GameEvents.RaiseRoomEntered(this);
        }

        void Awake()
        {
            GetComponent<BoxCollider>().isTrigger = true;
            rawValues = new float[settings.Count];
            for (int i = 0; i < settings.Count; i++)
            {
                rawValues[i] = settings[i].DefaultRaw;
            }
        }

        // World knobs (lights, bridges, bots) start at their defaults straight away.
        // Player knobs wait until the player walks in.
        void Start() => ApplyCurrentValues(false);

        void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<PlayerMotor>() != null)
            {
                Enter();
            }
        }

        void OnTriggerStay(Collider other)
        {
            if (!other.TryGetComponent(out PlayerMotor player))
            {
                return;
            }

            Vector3 pos = player.transform.position;
            if (Current == this)
            {
                lastStayPlayerPos = pos;
                hasLastStayPos = true;
                return;
            }

            bool moved = hasLastStayPos && (pos - lastStayPlayerPos).sqrMagnitude > 1e-4f;
            lastStayPlayerPos = pos;
            hasLastStayPos = true;

            if (Current != null && !moved)
            {
                return;
            }

            float localZ = transform.InverseTransformPoint(pos).z;
            if (localZ >= 0f && localZ <= RoomLength)
            {
                Enter();
            }
        }

        void OnDestroy()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        void OnValidate()
        {
            for (int i = 0; i < settings.Count; i++)
            {
                if (settings[i] == null)
                {
                    continue;
                }

                foreach (string problem in settings[i].FindProblems())
                {
                    Debug.LogWarning($"{name}: setting {i} '{settings[i].Label}': {problem}", this);
                }
            }
        }

        void ApplyCurrentValues(bool playerKnobs)
        {
            for (int i = 0; i < settings.Count; i++)
            {
                SettingBinding binding = settings[i];
                if (binding.Target != null && binding.Target.AffectsPlayer == playerKnobs)
                {
                    binding.Apply(rawValues[i], false);
                }
            }
        }

        int CheckIndex(int index)
        {
            if (index < 0 || index >= settings.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, $"{name} has {settings.Count} settings.");
            }

            return index;
        }

        internal void Configure(string newVersion, string newRoomName, Color accent, PatchNote note,
            ConventionBreak breaks, Transform respawn, IEnumerable<SettingBinding> newSettings)
        {
            version = newVersion;
            roomName = newRoomName;
            accentColor = accent;
            patchNote = note ?? throw new ArgumentNullException(nameof(note));
            conventionBreaks = breaks;
            respawnPoint = respawn;
            settings = new List<SettingBinding>(newSettings ?? throw new ArgumentNullException(nameof(newSettings)));
        }

        internal void ConfigureReset(bool showReset, SettingKnob triggerKnob)
        {
            showResetToDefault = showReset;
            resetTriggerKnob = triggerKnob;
        }

        internal void ConfigureToast(string message) => firstSettingToast = message ?? "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => Current = null;
    }
}
