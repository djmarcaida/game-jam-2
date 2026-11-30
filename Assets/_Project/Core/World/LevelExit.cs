using UnityEngine;

namespace KnownIssues.Core
{
    /// <summary>The real end of the level. Raises <see cref="GameEvents.LevelCompleted"/> once.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class LevelExit : MonoBehaviour
    {
        bool completed;

        void Reset() => GetComponent<Collider>().isTrigger = true;

        void Awake() => GetComponent<Collider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            if (completed || other.GetComponent<PlayerMotor>() == null)
            {
                return;
            }

            completed = true;
            GameEvents.RaiseLevelCompleted();
        }
    }
}
