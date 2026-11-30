using System;
using System.Collections.Generic;
using UnityEngine;

namespace KnownIssues.Bots
{
    /// <summary>
    /// The honest look of a security bot. Bots never lie, so their colours keep their normal meaning
    /// whatever the HUD does: steady red while patrolling, flickering hot red while chasing, amber while
    /// returning, dim red with the sight light off while parked (a parked bot never starts a chase).
    /// A spotlight at the visor shows the real sight: its range is <see cref="BotController.SightRange"/>,
    /// its cone is <see cref="BotController.SightAngle"/>, and it is tilted so the middle of the beam
    /// meets the floor at the edge of the sight range. Every <see cref="BotController.Reconfigured"/>
    /// flashes the visor white, so each Difficulty or Language change visibly lands on the bots.
    /// Reads only the public BotController API and writes only renderer property blocks and the light.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BotVisuals : MonoBehaviour
    {
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] BotController bot;

        [Tooltip("Visor, status band and beacon. Their emission shows the bot's state.")]
        [SerializeField] Renderer[] signalRenderers = Array.Empty<Renderer>();

        [Tooltip("Spot light at the visor. Range and cone follow the bot's real sight.")]
        [SerializeField] Light sightLight;

        [Header("State colours (HDR emission)")]
        [SerializeField, ColorUsage(false, true)] Color patrolColor = new Color(1f, 0.09f, 0.04f) * 1.4f;
        [SerializeField, ColorUsage(false, true)] Color chaseColor = new Color(1f, 0.015f, 0.01f) * 4f;
        [SerializeField, ColorUsage(false, true)] Color returnColor = new Color(1f, 0.17f, 0f) * 1.8f;
        [SerializeField, ColorUsage(false, true)] Color parkedColor = new Color(1f, 0.09f, 0.04f) * 0.45f;
        [SerializeField, ColorUsage(false, true)] Color flashColor = new Color(1f, 0.92f, 0.85f) * 8f;

        [Header("Sight light intensity")]
        [SerializeField, Min(0f)] float patrolLight = 3f;
        [SerializeField, Min(0f)] float chaseLight = 7f;
        [SerializeField, Min(0f)] float returnLight = 2f;
        [SerializeField, Min(0f)] float flashLight = 9f;
        [SerializeField, Range(0.05f, 1f)] float innerConeRatio = 0.45f;

        [Header("Timing")]
        [SerializeField, Min(0.05f)] float flashDuration = 0.4f;
        [SerializeField, Min(0.1f)] float blendSpeed = 12f;
        [SerializeField, Min(0f)] float chaseFlickerHz = 17f;
        [SerializeField, Range(0f, 1f)] float chaseFlickerDepth = 0.55f;

        MaterialPropertyBlock block;
        Color currentColor;
        float currentLight;
        float flashRemaining;
        float noiseSeed;
        bool subscribed;

        /// <summary>Remaining time of the acknowledge flash, in seconds. Zero when no flash is playing.</summary>
        public float FlashRemaining => flashRemaining;

        void Awake()
        {
            if (bot == null)
            {
                bot = GetComponent<BotController>();
            }

            block = new MaterialPropertyBlock();
            noiseSeed = (uint)GetHashCode() % 997u * 0.137f; // desynchronises the flicker of different bots
            currentColor = patrolColor;
            currentLight = patrolLight;
        }

        void OnEnable()
        {
            if (bot == null)
            {
                Debug.LogError($"{name}: BotVisuals needs a BotController on the same object.", this);
                enabled = false;
                return;
            }

            bot.Reconfigured += OnReconfigured;
            subscribed = true;
        }

        void OnDisable()
        {
            if (subscribed && bot != null)
            {
                bot.Reconfigured -= OnReconfigured;
            }

            subscribed = false;
        }

        void OnReconfigured() => flashRemaining = flashDuration;

        void LateUpdate()
        {
            bool parked = bot.IsParked;
            BotState state = bot.State;
            float blend = 1f - Mathf.Exp(-blendSpeed * Time.deltaTime);
            currentColor = Color.Lerp(currentColor, TargetColor(state, parked), blend);
            currentLight = Mathf.Lerp(currentLight, TargetLight(state, parked), blend);

            Color emission = currentColor;
            float intensity = currentLight;
            if (state == BotState.Chase && !parked && chaseFlickerHz > 0f)
            {
                float noise = Mathf.PerlinNoise(noiseSeed, Time.time * chaseFlickerHz);
                float factor = 1f - chaseFlickerDepth * noise;
                emission *= factor;
                intensity *= Mathf.Lerp(1f, factor, 0.6f);
            }

            if (flashRemaining > 0f)
            {
                flashRemaining = Mathf.Max(0f, flashRemaining - Time.deltaTime);
                float weight = Mathf.Clamp01(flashRemaining / flashDuration);
                weight *= weight;
                emission = Color.Lerp(emission, flashColor, weight);
                intensity = Mathf.Max(intensity, flashLight * weight);
            }

            Apply(emission, intensity);
        }

        Color TargetColor(BotState state, bool parked)
        {
            if (parked)
            {
                return parkedColor;
            }

            switch (state)
            {
                case BotState.Chase:
                    return chaseColor;
                case BotState.Return:
                    return returnColor;
                default:
                    return patrolColor;
            }
        }

        float TargetLight(BotState state, bool parked)
        {
            if (parked)
            {
                return 0f;
            }

            switch (state)
            {
                case BotState.Chase:
                    return chaseLight;
                case BotState.Return:
                    return returnLight;
                default:
                    return patrolLight;
            }
        }

        void Apply(Color emission, float intensity)
        {
            block.Clear();
            block.SetColor(EmissionColorId, emission);
            foreach (Renderer signal in signalRenderers)
            {
                if (signal != null)
                {
                    signal.SetPropertyBlock(block);
                }
            }

            if (sightLight == null)
            {
                return;
            }

            sightLight.enabled = intensity > 0.02f;
            sightLight.intensity = intensity;
            sightLight.color = Hue(emission);
            float range = bot.SightRange;
            sightLight.range = range;
            float cone = Mathf.Clamp(bot.SightAngle, 1f, 179f);
            sightLight.spotAngle = cone;
            sightLight.innerSpotAngle = cone * innerConeRatio;

            // Aim the centre of the beam at the floor where the sight range ends.
            float eyeHeight = Mathf.Max(0.1f, sightLight.transform.position.y - transform.position.y);
            float pitch = Mathf.Atan2(eyeHeight, Mathf.Max(0.1f, range)) * Mathf.Rad2Deg;
            sightLight.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        /// <summary>The colour of an HDR emission without its intensity, for a light.</summary>
        static Color Hue(Color hdr)
        {
            float max = Mathf.Max(hdr.r, Mathf.Max(hdr.g, hdr.b));
            return max > 0.0001f ? new Color(hdr.r / max, hdr.g / max, hdr.b / max, 1f) : Color.black;
        }

        /// <summary>Wires the visuals. Called by the editor builder.</summary>
        internal void Configure(BotController controller, IReadOnlyList<Renderer> signals, Light light)
        {
            if (controller == null)
            {
                throw new ArgumentNullException(nameof(controller));
            }

            if (signals == null)
            {
                throw new ArgumentNullException(nameof(signals));
            }

            var copy = new Renderer[signals.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = signals[i] != null
                    ? signals[i]
                    : throw new ArgumentException($"Signal renderer {i} is null.", nameof(signals));
            }

            bot = controller;
            signalRenderers = copy;
            sightLight = light;
        }

        /// <summary>The emission a state shows, without flicker or flash. Used by the builder and previews.</summary>
        internal Color ColorFor(BotState state, bool parked) => TargetColor(state, parked);

        /// <summary>Shows a state immediately, outside Play Mode. Used by the editor preview capture.</summary>
        internal void ApplyPreview(BotState state, bool parked, bool flash)
        {
            if (bot == null)
            {
                bot = GetComponent<BotController>();
            }

            block ??= new MaterialPropertyBlock();
            Color emission = flash ? flashColor : TargetColor(state, parked);
            Apply(emission, flash ? flashLight : TargetLight(state, parked));
        }
    }
}
