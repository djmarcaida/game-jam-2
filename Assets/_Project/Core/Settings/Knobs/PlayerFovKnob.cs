using UnityEngine;

namespace KnownIssues.Core
{
    /// <summary>Sets the player camera's field of view. Feedback plays at the player.</summary>
    public sealed class PlayerFovKnob : SettingKnob
    {
        [SerializeField, Range(30f, 120f)] float fovAtZero = 55f;
        [SerializeField, Range(30f, 120f)] float fovAtOne = 100f;

        public override bool AffectsPlayer => true;

        public override Transform FeedbackPoint =>
            PlayerMotor.Active != null ? PlayerMotor.Active.transform : base.FeedbackPoint;

        protected override void OnValueChanged(float value01, bool instant)
        {
            PlayerMotor player = PlayerMotor.Active;
            if (player == null)
            {
                Debug.LogWarning($"{name}: no active player to change.", this);
                return;
            }

            player.FieldOfView = Mathf.Lerp(fovAtZero, fovAtOne, value01);
        }
    }
}
