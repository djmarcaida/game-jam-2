using KnownIssues.Core;
using UnityEngine;

namespace KnownIssues.Feedback
{
    /// <summary>Setting knob that drives a <see cref="SteamVent"/>'s upward lift and steam plume.</summary>
    public sealed class VentKnob : SettingKnob
    {
        [SerializeField] SteamVent vent;

        public override Transform FeedbackPoint => vent != null ? vent.transform : base.FeedbackPoint;

        protected override void OnValueChanged(float value01, bool instant)
        {
            if (vent == null)
            {
                Debug.LogWarning($"{name}: VentKnob has no SteamVent assigned.", this);
                return;
            }

            vent.SetStrength(value01, instant);
        }

        internal void Configure(SteamVent targetVent) => vent = targetVent;
    }
}
