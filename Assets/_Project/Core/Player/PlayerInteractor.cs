using UnityEngine;

namespace KnownIssues.Core
{
    /// <summary>Something the player can use with E.</summary>
    public interface IInteractable
    {
        /// <summary>Short verb phrase for the prompt, for example "Read patch notes".</summary>
        string Prompt { get; }

        /// <summary>Where the UI should place the prompt (or misplace it, in Room 4).</summary>
        Transform PromptAnchor { get; }

        void Interact();
    }

    /// <summary>
    /// Finds the interactable the player is looking at and uses it on E.
    /// Raises <see cref="GameEvents.InteractTargetChanged"/> so the UI can show the prompt.
    /// </summary>
    [RequireComponent(typeof(PlayerMotor))]
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [SerializeField, Min(0.5f)] float reach = 3f;
        [SerializeField] LayerMask layers = ~0;

        PlayerMotor motor;
        IInteractable current;

        public IInteractable Current => current;

        void Awake() => motor = GetComponent<PlayerMotor>();

        void Update()
        {
            if (PauseService.IsPaused || motor.Camera == null)
            {
                return;
            }

            ChangeTarget(FindTarget());
            if (current != null && GameInput.Interact.WasPressedThisFrame())
            {
                current.Interact();
            }
        }

        IInteractable FindTarget()
        {
            Transform view = motor.Camera.transform;
            if (Physics.Raycast(view.position, view.forward, out RaycastHit hit, reach, layers, QueryTriggerInteraction.Ignore))
            {
                return hit.collider.GetComponentInParent<IInteractable>();
            }

            return null;
        }

        void ChangeTarget(IInteractable target)
        {
            if (ReferenceEquals(target, current))
            {
                return;
            }

            current = target;
            GameEvents.RaiseInteractTargetChanged(current);
        }
    }
}
