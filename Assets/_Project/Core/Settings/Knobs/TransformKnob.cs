using UnityEngine;

namespace KnownIssues.Core
{
    /// <summary>
    /// Moves an object between two local poses: a drawbridge, a sliding wall, a lift, a door.
    /// Value 0 is the first pose and 1 the second; values between are in between.
    /// </summary>
    public sealed class TransformKnob : SettingKnob
    {
        [Tooltip("The object to move. Empty means this object.")]
        [SerializeField] Transform target;
        [SerializeField] Vector3 positionAtZero;
        [SerializeField] Vector3 positionAtOne;
        [SerializeField] Vector3 rotationAtZero;
        [SerializeField] Vector3 rotationAtOne;
        [SerializeField, Min(0.01f)] float secondsToMove = 0.6f;

        float targetValue;
        float shownValue;

        Transform Moved => target != null ? target : transform;

        protected override void OnValueChanged(float value01, bool instant)
        {
            targetValue = value01;
            if (instant)
            {
                shownValue = value01;
                ApplyPose(shownValue);
            }
        }

        void Update()
        {
            if (Mathf.Approximately(shownValue, targetValue))
            {
                return;
            }

            shownValue = Mathf.MoveTowards(shownValue, targetValue, Time.deltaTime / secondsToMove);
            ApplyPose(shownValue);
        }

        void ApplyPose(float t)
        {
            Moved.localPosition = Vector3.Lerp(positionAtZero, positionAtOne, t);
            Moved.localRotation = Quaternion.Slerp(Quaternion.Euler(rotationAtZero), Quaternion.Euler(rotationAtOne), t);
        }

        internal void Configure(Transform moved, Vector3 posZero, Vector3 posOne, Vector3 rotZero, Vector3 rotOne, float seconds)
        {
            target = moved;
            positionAtZero = posZero;
            positionAtOne = posOne;
            rotationAtZero = rotZero;
            rotationAtOne = rotOne;
            secondsToMove = Mathf.Max(0.01f, seconds);
        }
    }
}
