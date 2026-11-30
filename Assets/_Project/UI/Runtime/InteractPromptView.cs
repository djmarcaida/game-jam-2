using System.Collections.Generic;
using KnownIssues.Core;
using TMPro;
using UnityEngine;

namespace KnownIssues.UI
{
    /// <summary>
    /// The "[E] Read patch notes" prompt, drawn over the target's PromptAnchor. With the WrongInteractPrompt
    /// convention break it is drawn over a different object instead: the nearest other interactable or
    /// <see cref="PromptDecoy"/> in the room, or a spot beside the target when there is none.
    /// The text stays true; only its position lies.
    /// </summary>
    public sealed class InteractPromptView : MonoBehaviour
    {
        const float DecoySearchRadius = 12f;
        const float FallbackSideOffset = 1.8f;

        readonly List<Transform> decoyAnchors = new List<Transform>();

        RectTransform box;
        TextMeshProUGUI text;
        IInteractable target;
        RoomController decoyRoom;

        public void Build(GameUI owner)
        {
            var image = Retro.Panel("InteractPrompt", transform, Retro.WindowBg);
            box = image.rectTransform;
            Retro.Place(box, Vector2.zero, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(320f, 42f));
            Retro.Bevel(box, 2f);
            text = Retro.Label("Text", box, "", 20f, Retro.Text, FontStyles.Bold, TMPro.TextAlignmentOptions.Center);
            Retro.Stretch(text.rectTransform, 4f);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            box.gameObject.SetActive(false);
        }

        void OnEnable() => GameEvents.InteractTargetChanged += OnTargetChanged;

        void OnDisable() => GameEvents.InteractTargetChanged -= OnTargetChanged;

        void OnTargetChanged(IInteractable newTarget)
        {
            target = newTarget;
            if (text != null && IsAlive(target))
            {
                text.text = $"[E] {target.Prompt}";
                box.sizeDelta = new Vector2(Mathf.Max(200f, text.preferredWidth + 36f), box.sizeDelta.y);
            }
        }

        void LateUpdate()
        {
            if (box == null)
            {
                return;
            }

            Camera view = PlayerMotor.Active != null ? PlayerMotor.Active.Camera : Camera.main;
            if (!IsAlive(target) || view == null || PauseService.IsPaused)
            {
                box.gameObject.SetActive(false);
                return;
            }

            Vector3 world = PromptWorldPosition(target, view);
            Vector3 screen = view.WorldToScreenPoint(world);
            if (screen.z <= 0f)
            {
                // If a WrongInteractPrompt decoy is behind the camera, fall back to the real anchor so [E] stays visible.
                screen = view.WorldToScreenPoint(target.PromptAnchor.position + Vector3.up * 0.4f);
                if (screen.z <= 0f)
                {
                    box.gameObject.SetActive(false);
                    return;
                }
            }

            box.gameObject.SetActive(true);
            box.position = new Vector3(screen.x, screen.y, 0f);
        }

        Vector3 PromptWorldPosition(IInteractable current, Camera view)
        {
            Vector3 truth = current.PromptAnchor.position + Vector3.up * 0.4f;
            RoomController room = RoomController.Current;
            if (room == null || !room.Breaks(ConventionBreak.WrongInteractPrompt))
            {
                return truth;
            }

            if (decoyRoom != room)
            {
                CollectDecoys(room);
            }

            Transform best = null;
            float bestDistance = DecoySearchRadius;
            foreach (Transform anchor in decoyAnchors)
            {
                if (anchor == null || anchor == current.PromptAnchor)
                {
                    continue;
                }

                float distance = Vector3.Distance(anchor.position, current.PromptAnchor.position);
                if (distance > 0.75f && distance < bestDistance)
                {
                    bestDistance = distance;
                    best = anchor;
                }
            }

            return best != null ? best.position + Vector3.up * 0.4f : truth + view.transform.right * FallbackSideOffset;
        }

        void CollectDecoys(RoomController room)
        {
            decoyRoom = room;
            decoyAnchors.Clear();
            foreach (MonoBehaviour behaviour in room.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour is IInteractable interactable)
                {
                    decoyAnchors.Add(interactable.PromptAnchor);
                }
                else if (behaviour is PromptDecoy decoy)
                {
                    decoyAnchors.Add(decoy.Anchor);
                }
            }
        }

        static bool IsAlive(IInteractable interactable) =>
            interactable != null && !(interactable is Object unityObject && unityObject == null);
    }
}
