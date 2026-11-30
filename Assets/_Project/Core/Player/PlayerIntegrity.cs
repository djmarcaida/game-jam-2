using System;
using UnityEngine;

namespace KnownIssues.Core
{
    /// <summary>Anything that can be hurt. Bots and hazards call this instead of knowing about the player.</summary>
    public interface IDamageable
    {
        void Damage(float amount, Vector3 sourcePosition);
    }

    /// <summary>
    /// The player's Integrity (health). At zero the player respawns at the current room's respawn point.
    /// Settings are kept on respawn.
    /// </summary>
    [RequireComponent(typeof(PlayerMotor))]
    public sealed class PlayerIntegrity : MonoBehaviour, IDamageable
    {
        [SerializeField, Min(1f)] float maxIntegrity = 100f;
        [SerializeField, Min(0f)] float regenPerSecond = 8f;
        [SerializeField, Min(0f)] float regenDelay = 3f;
        [Tooltip("Seconds after a hit during which further hits are ignored.")]
        [SerializeField, Min(0f)] float hitCooldown = 0.75f;

        PlayerMotor motor;
        float current;
        float lastHitTime = float.NegativeInfinity;
        Vector3 spawnPosition;
        Quaternion spawnRotation;

        public float Current => current;
        public float Max => maxIntegrity;

        public void Damage(float amount, Vector3 sourcePosition)
        {
            if (float.IsNaN(amount) || amount < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "Damage must be zero or more.");
            }

            if (Time.time < lastHitTime + hitCooldown)
            {
                return;
            }

            lastHitTime = Time.time;
            GameEvents.RaisePlayerDamaged(amount, sourcePosition);
            SetIntegrity(current - amount);
            if (current <= 0f)
            {
                Respawn();
            }
        }

        /// <summary>Instant respawn, for kill volumes under gaps.</summary>
        public void Kill()
        {
            lastHitTime = Time.time;
            SetIntegrity(0f);
            Respawn();
        }

        /// <summary>Sends the player back to the current room's checkpoint without flashing zero integrity.</summary>
        public void RespawnAtCheckpoint()
        {
            lastHitTime = Time.time;
            Respawn();
        }

        void Awake()
        {
            motor = GetComponent<PlayerMotor>();
            current = maxIntegrity;
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
        }

        void Start() => GameEvents.RaiseIntegrityChanged(current, maxIntegrity);

        void Update()
        {
            if (current >= maxIntegrity || Time.time < lastHitTime + regenDelay)
            {
                return;
            }

            SetIntegrity(current + regenPerSecond * Time.deltaTime);
        }

        void Respawn()
        {
            RoomController room = RoomController.Current;
            if (room != null)
            {
                motor.Teleport(room.RespawnPoint.position, room.RespawnPoint.rotation);
            }
            else
            {
                motor.Teleport(spawnPosition, spawnRotation);
            }

            SetIntegrity(maxIntegrity);
            GameEvents.RaisePlayerRespawned();
        }

        void SetIntegrity(float value)
        {
            float clamped = Mathf.Clamp(value, 0f, maxIntegrity);
            if (Mathf.Approximately(clamped, current))
            {
                return;
            }

            current = clamped;
            GameEvents.RaiseIntegrityChanged(current, maxIntegrity);
        }
    }
}
