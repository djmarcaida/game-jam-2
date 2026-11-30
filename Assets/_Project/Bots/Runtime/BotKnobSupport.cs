using System;
using System.Collections.Generic;
using KnownIssues.Core;
using UnityEngine;

namespace KnownIssues.Bots
{
    /// <summary>Shared checks for the three bot knobs.</summary>
    internal static class BotKnobSupport
    {
        /// <summary>Copies a bot list. Rejects a null list and null entries; an empty list is allowed.</summary>
        internal static BotController[] CopyBots(IReadOnlyList<BotController> bots)
        {
            if (bots == null)
            {
                throw new ArgumentNullException(nameof(bots));
            }

            BotController[] copy = new BotController[bots.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                if (bots[i] == null)
                {
                    throw new ArgumentException($"Bot {i} is null.", nameof(bots));
                }

                copy[i] = bots[i];
            }

            return copy;
        }

        /// <summary>The bot closest to the player, else the first live bot, else null.</summary>
        internal static Transform FeedbackBot(BotController[] bots)
        {
            PlayerMotor player = PlayerMotor.Active;
            BotController best = null;
            float bestSqr = float.PositiveInfinity;
            for (int i = 0; i < bots.Length; i++)
            {
                BotController bot = bots[i];
                if (bot == null)
                {
                    continue;
                }

                if (player == null)
                {
                    return bot.transform;
                }

                float sqr = (bot.transform.position - player.transform.position).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = bot;
                }
            }

            return best != null ? best.transform : null;
        }

        /// <summary>True when at least one bot is alive. Logs a warning, like PlayerJumpKnob, when none is.</summary>
        internal static bool HasBots(BotController[] bots, Component owner)
        {
            for (int i = 0; i < bots.Length; i++)
            {
                if (bots[i] != null)
                {
                    return true;
                }
            }

            Debug.LogWarning($"{owner.name}: no bots to change.", owner);
            return false;
        }

        /// <summary>Throws unless the value is finite and between 0 and 1.</summary>
        internal static void RequireUnit(float value01)
        {
            if (float.IsNaN(value01) || float.IsInfinity(value01) || value01 < 0f || value01 > 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(value01), value01, "Value must be between 0 and 1.");
            }
        }

        internal static void RequireFinite(float value, string paramName)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                throw new ArgumentException($"Value must be a finite number, got {value}.", paramName);
            }
        }
    }
}
