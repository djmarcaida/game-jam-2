using UnityEngine;

namespace KnownIssues.UI
{
    /// <summary>
    /// Opens, closes and glitches a UI panel. With an Animator controller (built by
    /// Working as Intended > P3 > Build UI Assets) the panel plays its Open, Close and Glitch clips;
    /// without one it falls back to a plain fade so the UI never breaks.
    /// Animator parameters: bool "Visible", trigger "Glitch". Clips animate the root CanvasGroup alpha
    /// and the scale and position of a child named "Window".
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class PanelAnimator : MonoBehaviour
    {
        static readonly int VisibleParam = Animator.StringToHash("Visible");
        static readonly int GlitchParam = Animator.StringToHash("Glitch");

        const float FallbackFadeSeconds = 0.15f;

        CanvasGroup group;
        Animator animator;
        bool visible;

        public bool IsVisible => visible;

        public void Init(RuntimeAnimatorController controller)
        {
            group = GetComponent<CanvasGroup>();
            group.alpha = 0f;
            SetInteractive(false);

            if (controller != null)
            {
                animator = gameObject.AddComponent<Animator>();
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                animator.runtimeAnimatorController = controller;
            }
        }

        public void Show()
        {
            visible = true;
            SetInteractive(true);
            if (HasAnimator)
            {
                animator.SetBool(VisibleParam, true);
            }
        }

        public void Hide()
        {
            visible = false;
            SetInteractive(false);
            if (HasAnimator)
            {
                animator.SetBool(VisibleParam, false);
            }
        }

        /// <summary>Plays the glitch clip once. Only fake screens and lying widgets call this.</summary>
        public void Glitch()
        {
            if (HasAnimator && visible)
            {
                animator.SetTrigger(GlitchParam);
            }
        }

        /// <summary>Snaps to hidden with no animation, for resets.</summary>
        public void HideInstantly()
        {
            Hide();
            if (HasAnimator)
            {
                animator.Rebind();
                animator.Update(0f);
            }

            group.alpha = 0f;
        }

        bool HasAnimator => animator != null && animator.runtimeAnimatorController != null;

        void Update()
        {
            if (HasAnimator || group == null)
            {
                return;
            }

            float target = visible ? 1f : 0f;
            group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime / FallbackFadeSeconds);
        }

        void SetInteractive(bool on)
        {
            group.interactable = on;
            group.blocksRaycasts = on;
        }
    }
}
