using System;
using System.Collections.Generic;
using KnownIssues.Core;
using UnityEngine;

namespace KnownIssues.Bots
{
    /// <summary>
    /// "Show Hints" knob. 0 to 1 maps linearly to every bot's sight range.
    /// The toggle is advertised as a hint display, but it really changes how far the bots can see.
    /// </summary>
    public sealed class BotSightKnob : SettingKnob
    {
        [SerializeField] BotController[] bots = Array.Empty<BotController>();
        [SerializeField, Min(0.1f)] float rangeAtZero = 7f;
        [SerializeField, Min(0.1f)] float rangeAtOne = 12f;

        public override Transform FeedbackPoint
        {
            get
            {
                Transform bot = BotKnobSupport.FeedbackBot(bots);
                return bot != null ? bot : base.FeedbackPoint;
            }
        }

        /// <summary>The sight range in metres for a knob value.</summary>
        public float RangeFor(float value01)
        {
            BotKnobSupport.RequireUnit(value01);
            return Mathf.Lerp(rangeAtZero, rangeAtOne, value01);
        }

        protected override void OnValueChanged(float value01, bool instant)
        {
            if (!BotKnobSupport.HasBots(bots, this))
            {
                return;
            }

            float range = RangeFor(value01);
            for (int i = 0; i < bots.Length; i++)
            {
                if (bots[i] != null)
                {
                    bots[i].SetSightRange(range);
                }
            }
        }

        internal void Configure(IReadOnlyList<BotController> newBots, float newRangeAtZero, float newRangeAtOne)
        {
            BotController[] copy = BotKnobSupport.CopyBots(newBots);
            BotKnobSupport.RequireFinite(newRangeAtZero, nameof(newRangeAtZero));
            BotKnobSupport.RequireFinite(newRangeAtOne, nameof(newRangeAtOne));
            if (newRangeAtZero <= 0f || newRangeAtOne <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(newRangeAtZero),
                    $"Ranges must be above zero, got {newRangeAtZero} and {newRangeAtOne}.");
            }

            bots = copy;
            rangeAtZero = newRangeAtZero;
            rangeAtOne = newRangeAtOne;
        }
    }
}
