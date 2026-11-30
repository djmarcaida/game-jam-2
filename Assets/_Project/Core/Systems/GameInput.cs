using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KnownIssues.Core
{
    /// <summary>
    /// Gameplay input actions, defined in code so nobody has to wire up an asset.
    /// Arrow keys are left free for menu navigation.
    /// </summary>
    public static class GameInput
    {
        static InputAction move;
        static InputAction look;
        static InputAction jump;
        static InputAction interact;
        static InputAction toggleSettings;

        /// <summary>WASD or left stick, as a Vector2.</summary>
        public static InputAction Move => Ensure(ref move, CreateMove);

        /// <summary>Mouse delta or right stick, as a Vector2.</summary>
        public static InputAction Look => Ensure(ref look, CreateLook);

        public static InputAction Jump => Ensure(ref jump, () => CreateButton("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth"));

        public static InputAction Interact => Ensure(ref interact, () => CreateButton("Interact", "<Keyboard>/e", "<Gamepad>/buttonWest"));

        public static InputAction ToggleSettings => Ensure(ref toggleSettings, () => CreateButton("ToggleSettings", "<Keyboard>/escape", "<Keyboard>/tab", "<Gamepad>/start"));

        static InputAction Ensure(ref InputAction action, Func<InputAction> create)
        {
            if (action == null)
            {
                action = create();
                action.Enable();
            }

            return action;
        }

        static InputAction CreateMove()
        {
            var action = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            action.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            action.AddBinding("<Gamepad>/leftStick");
            return action;
        }

        static InputAction CreateLook()
        {
            var action = new InputAction("Look", InputActionType.Value, expectedControlType: "Vector2");
            action.AddBinding("<Mouse>/delta");
            action.AddBinding("<Gamepad>/rightStick").WithProcessor("scaleVector2(x=12,y=12)");
            return action;
        }

        static InputAction CreateButton(string name, params string[] bindings)
        {
            var action = new InputAction(name, InputActionType.Button);
            foreach (string path in bindings)
            {
                action.AddBinding(path);
            }

            return action;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode()
        {
            Release(ref move);
            Release(ref look);
            Release(ref jump);
            Release(ref interact);
            Release(ref toggleSettings);
        }

        static void Release(ref InputAction action)
        {
            if (action == null)
            {
                return;
            }

            action.Disable();
            action.Dispose();
            action = null;
        }
    }
}
