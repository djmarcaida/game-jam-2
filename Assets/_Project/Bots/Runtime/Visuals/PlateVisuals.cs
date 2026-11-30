using System;
using System.Collections.Generic;
using UnityEngine;

namespace KnownIssues.Bots
{
    /// <summary>
    /// Shows the circuit from a pressure plate to the door it opens. Unpowered, the plate, the dashed
    /// path and the door lamp glow faintly so the player can trace the link from the entry. When the
    /// plate is pressed, the plate lights at once and the power runs along the path (plate to door,
    /// segment by segment) until the door lamp lights; a slow shimmer keeps flowing towards the door
    /// while it stays pressed. On release the power drains back to the plate.
    /// Reads only <see cref="PressurePlate.IsPressed"/> and <see cref="PressurePlate.PressedChanged"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlateVisuals : MonoBehaviour
    {
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] PressurePlate plate;

        [Tooltip("The plate's rim and inlay. They react first.")]
        [SerializeField] Renderer[] plateRenderers = Array.Empty<Renderer>();

        [Tooltip("Path segments in order from the plate to the door.")]
        [SerializeField] Renderer[] pathRenderers = Array.Empty<Renderer>();

        [Tooltip("The lamp over the door. It lights when the power arrives.")]
        [SerializeField] Renderer[] doorRenderers = Array.Empty<Renderer>();

        [SerializeField, ColorUsage(false, true)] Color idleColor = new Color(1f, 0.7f, 0.26f) * 0.7f;
        [SerializeField, ColorUsage(false, true)] Color idlePlateColor = new Color(1f, 0.7f, 0.26f) * 1.2f;
        [SerializeField, ColorUsage(false, true)] Color poweredColor = new Color(1f, 0.7f, 0.26f) * 4f;
        [SerializeField, Min(0.1f)] float fillSegmentsPerSecond = 36f;
        [SerializeField, Min(0.1f)] float drainSegmentsPerSecond = 90f;
        [SerializeField, Min(0f)] float shimmerSpeed = 7f;
        [SerializeField, Range(0f, 1f)] float shimmerDepth = 0.3f;

        MaterialPropertyBlock block;
        float front;
        float plateLevel;
        bool pressed;
        bool subscribed;
        bool dirty = true;

        /// <summary>How far the power has travelled: 0 unpowered, PathLength + 1 when the door lamp is lit.</summary>
        public float PowerFront => front;

        /// <summary>Number of path segments between the plate and the door.</summary>
        public int PathLength => pathRenderers.Length;

        void Awake()
        {
            if (plate == null)
            {
                plate = GetComponent<PressurePlate>();
            }

            block = new MaterialPropertyBlock();
        }

        void OnEnable()
        {
            if (plate == null)
            {
                Debug.LogError($"{name}: PlateVisuals needs a PressurePlate.", this);
                enabled = false;
                return;
            }

            plate.PressedChanged += OnPressedChanged;
            subscribed = true;
            pressed = plate.IsPressed;
            front = pressed ? Full : 0f;
            plateLevel = pressed ? 1f : 0f;
            dirty = true;
        }

        void OnDisable()
        {
            if (subscribed && plate != null)
            {
                plate.PressedChanged -= OnPressedChanged;
            }

            subscribed = false;
        }

        float Full => pathRenderers.Length + 1f;

        void OnPressedChanged(bool isPressed)
        {
            pressed = isPressed;
            dirty = true;
        }

        void Update()
        {
            float target = pressed ? Full : 0f;
            float rate = pressed ? fillSegmentsPerSecond : drainSegmentsPerSecond;
            float nextFront = Mathf.MoveTowards(front, target, rate * Time.deltaTime);
            float nextPlate = Mathf.MoveTowards(plateLevel, pressed ? 1f : 0f, Time.deltaTime * 8f);
            bool animating = pressed || !Mathf.Approximately(nextFront, front) || !Mathf.Approximately(nextPlate, plateLevel);
            front = nextFront;
            plateLevel = nextPlate;
            if (animating || dirty)
            {
                ApplyAll(Time.time);
                dirty = false;
            }
        }

        void ApplyAll(float time)
        {
            Color plateColor = Color.Lerp(idlePlateColor, poweredColor, plateLevel);
            SetAll(plateRenderers, plateColor);

            for (int i = 0; i < pathRenderers.Length; i++)
            {
                float lit = Mathf.Clamp01(front - i);
                float shimmer = 1f - shimmerDepth * 0.5f * (1f + Mathf.Sin(i * 0.7f - time * shimmerSpeed));
                Color color = Color.Lerp(idleColor, poweredColor * Mathf.Lerp(1f, shimmer, lit), lit);
                Set(pathRenderers[i], color);
            }

            float doorLit = Mathf.Clamp01(front - pathRenderers.Length);
            SetAll(doorRenderers, Color.Lerp(idleColor, poweredColor * 1.2f, doorLit));
        }

        void SetAll(Renderer[] renderers, Color emission)
        {
            foreach (Renderer target in renderers)
            {
                Set(target, emission);
            }
        }

        void Set(Renderer target, Color emission)
        {
            if (target == null)
            {
                return;
            }

            block.Clear();
            block.SetColor(EmissionColorId, emission);
            target.SetPropertyBlock(block);
        }

        /// <summary>Wires the visuals. Called by the editor builder.</summary>
        internal void Configure(PressurePlate source, IReadOnlyList<Renderer> plateGlow, IReadOnlyList<Renderer> path,
            IReadOnlyList<Renderer> doorLamp)
        {
            plate = source != null ? source : throw new ArgumentNullException(nameof(source));
            plateRenderers = Copy(plateGlow, nameof(plateGlow));
            pathRenderers = Copy(path, nameof(path));
            doorRenderers = Copy(doorLamp, nameof(doorLamp));
        }

        /// <summary>Shows a power level immediately, outside Play Mode (0 idle, 1 fully powered). Used by previews.</summary>
        internal void ApplyPreview(float power01)
        {
            block ??= new MaterialPropertyBlock();
            front = Mathf.Clamp01(power01) * Full;
            plateLevel = power01 > 0f ? 1f : 0f;
            ApplyAll(0f);
        }

        /// <summary>The emission each part shows when idle and when powered. Used by the builder and previews.</summary>
        internal Color IdleColor => idleColor;
        internal Color IdlePlateColor => idlePlateColor;
        internal Color PoweredColor => poweredColor;

        static Renderer[] Copy(IReadOnlyList<Renderer> source, string parameter)
        {
            if (source == null)
            {
                throw new ArgumentNullException(parameter);
            }

            var copy = new Renderer[source.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = source[i] != null ? source[i] : throw new ArgumentException($"Renderer {i} is null.", parameter);
            }

            return copy;
        }
    }
}
