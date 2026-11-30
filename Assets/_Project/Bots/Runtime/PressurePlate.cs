using System;
using KnownIssues.Core;
using UnityEngine;

namespace KnownIssues.Bots
{
    /// <summary>
    /// Weight sensor. Counts the distinct bots and the player whose colliders overlap its trigger BoxCollider.
    /// It polls in FixedUpdate, so a bot that is disabled or destroyed drops out on the next physics step.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class PressurePlate : MonoBehaviour
    {
        const int BufferSize = 64;

        [SerializeField, Min(1)] int requiredCount = 1;
        [SerializeField] bool countBots = true;
        [SerializeField] bool countPlayer = true;

        readonly Collider[] overlaps = new Collider[BufferSize];
        readonly BotController[] seenBots = new BotController[BufferSize];
        BoxCollider box;
        bool pressed;
        bool warnedFullBuffer;

        public int Count { get; private set; }
        public int RequiredCount => requiredCount;
        public bool IsPressed => pressed;

        /// <summary>Raised when the plate becomes pressed (true) or released (false).</summary>
        public event Action<bool> PressedChanged;

        internal void Configure(int newRequiredCount, bool newCountBots, bool newCountPlayer)
        {
            if (newRequiredCount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(newRequiredCount), newRequiredCount, "A plate needs at least 1.");
            }

            if (!newCountBots && !newCountPlayer)
            {
                throw new ArgumentException("A plate must count bots, the player, or both.");
            }

            requiredCount = newRequiredCount;
            countBots = newCountBots;
            countPlayer = newCountPlayer;
        }

        void Awake()
        {
            box = GetComponent<BoxCollider>();
            box.isTrigger = true;
        }

        void OnDisable() => Publish(0);

        void FixedUpdate() => Publish(CountOverlaps());

        int CountOverlaps()
        {
            Transform t = box.transform;
            Vector3 scale = t.lossyScale;
            Vector3 halfExtents = new Vector3(
                Mathf.Abs(box.size.x * scale.x), Mathf.Abs(box.size.y * scale.y), Mathf.Abs(box.size.z * scale.z)) * 0.5f;
            int hits = Physics.OverlapBoxNonAlloc(
                t.TransformPoint(box.center), halfExtents, overlaps, t.rotation, ~0, QueryTriggerInteraction.Collide);

            if (hits == BufferSize && !warnedFullBuffer)
            {
                warnedFullBuffer = true;
                Debug.LogWarning($"{name}: more than {BufferSize} colliders overlap the plate; some may not be counted.", this);
            }

            int botCount = 0;
            bool playerFound = false;
            for (int i = 0; i < hits; i++)
            {
                Collider other = overlaps[i];
                if (countBots)
                {
                    BotController bot = other.GetComponentInParent<BotController>();
                    if (bot != null && AddIfNew(bot, botCount))
                    {
                        botCount++;
                        continue;
                    }
                }

                if (countPlayer && !playerFound && other.GetComponentInParent<PlayerMotor>() != null)
                {
                    playerFound = true;
                }
            }

            return botCount + (playerFound ? 1 : 0);
        }

        bool AddIfNew(BotController bot, int seenSoFar)
        {
            for (int i = 0; i < seenSoFar; i++)
            {
                if (seenBots[i] == bot)
                {
                    return false;
                }
            }

            seenBots[seenSoFar] = bot;
            return true;
        }

        void Publish(int count)
        {
            Count = count;
            bool nowPressed = count >= requiredCount;
            if (nowPressed == pressed)
            {
                return;
            }

            pressed = nowPressed;
            PressedChanged?.Invoke(nowPressed);
        }
    }
}
