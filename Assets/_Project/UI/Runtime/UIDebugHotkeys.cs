using KnownIssues.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KnownIssues.UI
{
    /// <summary>
    /// Test keys for the P3 sandbox (editor and development builds only):
    /// F1 fake Pause, F2 fake Game Over, F3 fake Loading, F4 fake Victory, F5 real end screen,
    /// F6 toast, F7 take 15 damage, F8 show a test patch note.
    /// </summary>
    public sealed class UIDebugHotkeys : MonoBehaviour
    {
        void Update()
        {
            if (!(Application.isEditor || Debug.isDebugBuild) || Keyboard.current == null)
            {
                return;
            }

            Keyboard k = Keyboard.current;
            if (k.f1Key.wasPressedThisFrame) GameEvents.RaiseFakeScreenRequested(FakeScreenType.Pause);
            if (k.f2Key.wasPressedThisFrame) GameEvents.RaiseFakeScreenRequested(FakeScreenType.GameOver);
            if (k.f3Key.wasPressedThisFrame) GameEvents.RaiseFakeScreenRequested(FakeScreenType.Loading);
            if (k.f4Key.wasPressedThisFrame) GameEvents.RaiseFakeScreenRequested(FakeScreenType.Victory);
            if (k.f5Key.wasPressedThisFrame) GameEvents.RaiseLevelCompleted();
            if (k.f6Key.wasPressedThisFrame) Toasts.Show("Everything is working as intended.");
            if (k.f7Key.wasPressedThisFrame && PlayerMotor.Active != null && PlayerMotor.Active.TryGetComponent(out IDamageable target))
            {
                target.Damage(15f, PlayerMotor.Active.transform.position + PlayerMotor.Active.transform.forward);
            }

            if (k.f8Key.wasPressedThisFrame)
            {
                GameEvents.RaisePatchNoteOpened(new PatchNote("v9.9", "Test card",
                    new[] { "Fixed everything." }, new[] { "This card is a test." }, false));
            }
        }
    }
}
