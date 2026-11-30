using System;
using System.Collections.Generic;
using KnownIssues.Core;
using UnityEngine;

namespace KnownIssues.Bots
{
    /// <summary>
    /// "Language" knob. Each language really picks which patrol route every bot walks.
    /// The value maps to a route index across the route count.
    /// </summary>
    public sealed class BotRouteKnob : SettingKnob
    {
        [SerializeField] BotController[] bots = Array.Empty<BotController>();
        [SerializeField, Min(1)] int routeCount = 3;

        public int RouteCount => routeCount;

        public override Transform FeedbackPoint
        {
            get
            {
                Transform bot = BotKnobSupport.FeedbackBot(bots);
                return bot != null ? bot : base.FeedbackPoint;
            }
        }

        /// <summary>The route index for a knob value: round(value * (routeCount - 1)), kept inside the range.</summary>
        public static int IndexFor(float value01, int routeCount)
        {
            if (routeCount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(routeCount), routeCount, "A knob needs at least one route.");
            }

            BotKnobSupport.RequireFinite(value01, nameof(value01));
            return Mathf.Clamp(Mathf.RoundToInt(value01 * (routeCount - 1)), 0, routeCount - 1);
        }

        protected override void OnValueChanged(float value01, bool instant)
        {
            if (!BotKnobSupport.HasBots(bots, this))
            {
                return;
            }

            int index = IndexFor(value01, routeCount);
            for (int i = 0; i < bots.Length; i++)
            {
                BotController bot = bots[i];
                if (bot == null)
                {
                    continue;
                }

                if (bot.RouteCount < routeCount)
                {
                    Debug.LogError($"{name}: bot '{bot.name}' has {bot.RouteCount} routes but the knob needs {routeCount}.", bot);
                    continue;
                }

                bot.SelectRoute(index);
            }
        }

        internal void Configure(IReadOnlyList<BotController> newBots, int newRouteCount)
        {
            BotController[] copy = BotKnobSupport.CopyBots(newBots);
            if (newRouteCount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(newRouteCount), newRouteCount, "A knob needs at least one route.");
            }

            bots = copy;
            routeCount = newRouteCount;
        }
    }
}
