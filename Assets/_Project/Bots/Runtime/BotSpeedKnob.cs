using System;
using System.Collections.Generic;
using KnownIssues.Core;
using UnityEngine;

namespace KnownIssues.Bots
{
    /// <summary>
    /// Difficulty knob. 0 to 1 maps linearly to every bot's patrol speed. The setting list calls it
    /// "Difficulty", but a higher value really makes the bots faster.
    /// </summary>
    public sealed class BotSpeedKnob : SettingKnob
    {
        [SerializeField] BotController[] bots = Array.Empty<BotController>();
        [SerializeField, Min(0f)] float speedAtZero = 1.5f;
        [SerializeField, Min(0f)] float speedAtOne = 6.5f;

        public override Transform FeedbackPoint
        {
            get
            {
                Transform bot = BotKnobSupport.FeedbackBot(bots);
                return bot != null ? bot : base.FeedbackPoint;
            }
        }

        /// <summary>The patrol speed in m/s for a knob value.</summary>
        public float SpeedFor(float value01)
        {
            BotKnobSupport.RequireUnit(value01);
            return Mathf.Lerp(speedAtZero, speedAtOne, value01);
        }

        protected override void OnValueChanged(float value01, bool instant)
        {
            if (!BotKnobSupport.HasBots(bots, this))
            {
                return;
            }

            float speed = SpeedFor(value01);
            for (int i = 0; i < bots.Length; i++)
            {
                if (bots[i] != null)
                {
                    bots[i].SetBaseSpeed(speed);
                }
            }
        }

        internal void Configure(IReadOnlyList<BotController> newBots, float newSpeedAtZero, float newSpeedAtOne)
        {
            BotController[] copy = BotKnobSupport.CopyBots(newBots);
            BotKnobSupport.RequireFinite(newSpeedAtZero, nameof(newSpeedAtZero));
            BotKnobSupport.RequireFinite(newSpeedAtOne, nameof(newSpeedAtOne));
            if (newSpeedAtZero < 0f || newSpeedAtOne < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(newSpeedAtZero),
                    $"Speeds must be zero or more, got {newSpeedAtZero} and {newSpeedAtOne}.");
            }

            bots = copy;
            speedAtZero = newSpeedAtZero;
            speedAtOne = newSpeedAtOne;
        }
    }
}
