using UnityEngine;

namespace KnownIssues.Core
{
    /// <summary>Sets the player's jump height. Feedback plays at the player.</summary>
    public sealed class PlayerJumpKnob : SettingKnob
    {
        [SerializeField, Min(0f)] float heightAtZero = 0.8f;
        [SerializeField, Min(0f)] float heightAtOne = 2.4f;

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

            player.JumpHeight = Mathf.Lerp(heightAtZero, heightAtOne, value01);
        }
    }
}
