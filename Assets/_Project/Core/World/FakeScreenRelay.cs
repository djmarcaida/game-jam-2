using UnityEngine;

namespace KnownIssues.Core
{
    /// <summary>
    /// Trigger volume in Core rooms (such as Room 5's credits corridor) that raises
    /// <see cref="GameEvents.FakeScreenRequested"/> without cross-assembly dependencies on UI.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class FakeScreenRelay : MonoBehaviour
    {
        [SerializeField] FakeScreenType screenType = FakeScreenType.Victory;
        [SerializeField] bool triggerOnce = true;

        bool triggered;

        void Reset() => GetComponent<Collider>().isTrigger = true;

        void Awake() => GetComponent<Collider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            if (triggerOnce && triggered)
            {
                return;
            }

            if (other.GetComponent<PlayerMotor>() == null)
            {
                return;
            }

            triggered = true;
            GameEvents.RaiseFakeScreenRequested(screenType);
        }

        internal void Configure(FakeScreenType type, bool once)
        {
            screenType = type;
            triggerOnce = once;
        }
    }
}
