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
        [SerializeField, Min(0.05f)] float aimRadius = 0.35f;
        [SerializeField, Min(0.5f)] float nearbyRadius = 1.6f;
        [SerializeField] LayerMask layers = ~0;

        readonly Collider[] nearbyBuffer = new Collider[16];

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
                IInteractable direct = hit.collider.GetComponentInParent<IInteractable>();
                if (direct != null)
                {
                    return direct;
                }
            }

            if (Physics.SphereCast(view.position, aimRadius, view.forward, out RaycastHit sphereHit, reach, layers, QueryTriggerInteraction.Ignore))
            {
                IInteractable aimed = sphereHit.collider.GetComponentInParent<IInteractable>();
                if (aimed != null)
                {
                    return aimed;
                }
            }

            Vector3 chest = transform.position + Vector3.up * 0.9f;
            int count = Physics.OverlapSphereNonAlloc(chest, nearbyRadius, nearbyBuffer, layers, QueryTriggerInteraction.Ignore);
            IInteractable best = null;
            float bestDistSqr = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                IInteractable candidate = nearbyBuffer[i].GetComponentInParent<IInteractable>();
                if (candidate == null)
                {
                    continue;
                }

                Vector3 anchorPos = candidate.PromptAnchor != null ? candidate.PromptAnchor.position : nearbyBuffer[i].bounds.center;
                Vector3 toTarget = anchorPos - view.position;
                float distSqr = toTarget.sqrMagnitude;
                if (distSqr > 0.001f && Vector3.Dot(view.forward, toTarget.normalized) < 0.2f)
                {
                    continue;
                }

                if (distSqr < bestDistSqr)
                {
                    bestDistSqr = distSqr;
                    best = candidate;
                }
            }

            return best;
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
