using System;
using System.Collections.Generic;
using KnownIssues.Core;
using UnityEngine;

namespace KnownIssues.Bots
{
    /// <summary>
    /// Exit door. Open while any linked plate is pressed, or while <see cref="SetOpen"/> asked for it.
    /// The Animator bool "Open" drives the panels. The door will not close while the player stands inside
    /// the optional doorway clearance box, so it never crushes them.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class Door : MonoBehaviour
    {
        public const string AnimatorOpenParam = "Open";

        static readonly int OpenHash = Animator.StringToHash(AnimatorOpenParam);

        [SerializeField] PressurePlate[] plates = Array.Empty<PressurePlate>();
        [Tooltip("Trigger box over the doorway. The door stays open while the player is inside it.")]
        [SerializeField] BoxCollider doorwayClearance;
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip openClip;
        [SerializeField] AudioClip closeClip;

        Animator animator;
        bool manualOpen;
        bool isOpen;
        PlayerMotor cachedPlayer;
        CharacterController cachedPlayerBody;

        public bool IsOpen => isOpen;

        /// <summary>Raised when the door opens (true) or closes (false).</summary>
        public event Action<bool> OpenChanged;

        /// <summary>Opens or closes the door by hand, for tests and other rooms. A pressed plate still holds it open.</summary>
        public void SetOpen(bool open)
        {
            manualOpen = open;
            Evaluate();
        }

        internal void Configure(IReadOnlyList<PressurePlate> newPlates, BoxCollider newDoorwayClearance, AudioSource newAudioSource)
        {
            if (newPlates == null)
            {
                throw new ArgumentNullException(nameof(newPlates));
            }

            PressurePlate[] copy = new PressurePlate[newPlates.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                if (newPlates[i] == null)
                {
                    throw new ArgumentException($"Plate {i} is null.", nameof(newPlates));
                }

                copy[i] = newPlates[i];
            }

            plates = copy;
            doorwayClearance = newDoorwayClearance;
            audioSource = newAudioSource;
        }

        void Awake() => animator = GetComponent<Animator>();

        void Start() => SyncAnimator();

        void Update() => Evaluate();

        void Evaluate()
        {
            bool wanted = manualOpen || AnyPlatePressed();
            if (wanted == isOpen)
            {
                return;
            }

            if (!wanted && PlayerInDoorway())
            {
                return;
            }

            isOpen = wanted;
            SyncAnimator();
            PlayClip(wanted ? openClip : closeClip);
            OpenChanged?.Invoke(wanted);
        }

        bool AnyPlatePressed()
        {
            for (int i = 0; i < plates.Length; i++)
            {
                if (plates[i] != null && plates[i].IsPressed)
                {
                    return true;
                }
            }

            return false;
        }

        bool PlayerInDoorway()
        {
            PlayerMotor player = PlayerMotor.Active;
            if (doorwayClearance == null || player == null)
            {
                return false;
            }

            if (!ReferenceEquals(cachedPlayer, player))
            {
                cachedPlayer = player;
                cachedPlayerBody = player.GetComponent<CharacterController>();
            }

            Bounds playerBounds = cachedPlayerBody != null
                ? cachedPlayerBody.bounds
                : new Bounds(player.transform.position, Vector3.zero);
            return doorwayClearance.bounds.Intersects(playerBounds);
        }

        void SyncAnimator()
        {
            // Doors built at runtime (tests) have no controller, and SetBool would log a warning.
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.SetBool(OpenHash, isOpen);
            }
        }

        void PlayClip(AudioClip clip)
        {
            if (audioSource != null && clip != null)
            {
                audioSource.PlayOneShot(clip);
            }
        }
    }
}
