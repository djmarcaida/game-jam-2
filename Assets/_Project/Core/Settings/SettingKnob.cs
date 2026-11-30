using System;
using UnityEngine;

namespace KnownIssues.Core
{
    /// <summary>
    /// Anything in the world that a setting can secretly control: a light, a bridge, the player's jump,
    /// the bots' speed. Subclasses implement <see cref="OnValueChanged"/>; the base class validates the
    /// value and tells Feedback where to play the honest sound and sparks.
    /// </summary>
    public abstract class SettingKnob : MonoBehaviour
    {
        [Tooltip("Where the feedback sound and sparks play. Empty means this object.")]
        [SerializeField] Transform feedbackPoint;

        [Tooltip("What this knob really changes. For the team and the deck; never shown in game.")]
        [SerializeField, TextArea] string trueEffect = "";

        /// <summary>The last value applied, from 0 to 1.</summary>
        public float Value { get; private set; }

        /// <summary>Where Feedback plays this knob's sound and particles.</summary>
        public virtual Transform FeedbackPoint => feedbackPoint != null ? feedbackPoint : transform;

        /// <summary>
        /// True for knobs that change the player (jump, field of view). Their room re-applies them every
        /// time the player walks in, because another room may have changed the same property.
        /// </summary>
        public virtual bool AffectsPlayer => false;

        public string TrueEffect => trueEffect;

        /// <summary>Changes the knob and raises <see cref="GameEvents.SettingApplied"/> so Feedback can react.</summary>
        public void Set(float value01)
        {
            Value = Validate(value01);
            OnValueChanged(Value, false);
            GameEvents.RaiseSettingApplied(this, Value);
        }

        /// <summary>Changes the knob instantly with no feedback. Rooms use this to apply their defaults.</summary>
        public void SetQuietly(float value01)
        {
            Value = Validate(value01);
            OnValueChanged(Value, true);
        }

        /// <param name="value01">The new value, already clamped to 0..1.</param>
        /// <param name="instant">True when the change should snap instead of animating.</param>
        protected abstract void OnValueChanged(float value01, bool instant);

        internal void ConfigureFeedbackPoint(Transform point, string effect)
        {
            feedbackPoint = point;
            trueEffect = effect ?? "";
        }

        static float Validate(float value01)
        {
            if (float.IsNaN(value01) || float.IsInfinity(value01))
            {
                throw new ArgumentException($"Knob value must be a finite number, got {value01}.", nameof(value01));
            }

            return Mathf.Clamp01(value01);
        }
    }
}
