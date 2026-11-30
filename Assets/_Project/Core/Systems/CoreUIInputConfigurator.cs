using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace KnownIssues.Core
{
    /// <summary>
    /// Configures <see cref="InputSystemUIInputModule"/> to navigate menus with arrow keys and D-pad only,
    /// leaving WASD and Space free for player movement while the Settings overlay is open.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(InputSystemUIInputModule))]
    public sealed class CoreUIInputConfigurator : MonoBehaviour
    {
        readonly List<InputActionReference> createdReferences = new List<InputActionReference>();
        InputSystemUIInputModule uiModule;
        InputActionAsset runtimeAsset;

        public InputActionAsset ActiveActionsAsset => runtimeAsset;

        void Awake()
        {
            uiModule = GetComponent<InputSystemUIInputModule>();
            BuildAndBindActions();
        }

        void OnEnable()
        {
            if (runtimeAsset != null && !runtimeAsset.enabled)
            {
                runtimeAsset.Enable();
            }
        }

        void OnDisable()
        {
            if (runtimeAsset != null && runtimeAsset.enabled)
            {
                runtimeAsset.Disable();
            }
        }

        void OnDestroy()
        {
            if (runtimeAsset != null)
            {
                runtimeAsset.Disable();
                Destroy(runtimeAsset);
                runtimeAsset = null;
            }

            foreach (InputActionReference reference in createdReferences)
            {
                if (reference != null)
                {
                    Destroy(reference);
                }
            }

            createdReferences.Clear();
        }

        void BuildAndBindActions()
        {
            runtimeAsset = ScriptableObject.CreateInstance<InputActionAsset>();
            runtimeAsset.name = "KnownIssues_UI_RuntimeActions";
            runtimeAsset.hideFlags = HideFlags.DontSave;

            var uiMap = new InputActionMap("UI");
            runtimeAsset.AddActionMap(uiMap);

            InputAction navigate = uiMap.AddAction("Navigate", InputActionType.Value);
            navigate.expectedControlType = "Vector2";
            navigate.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            navigate.AddBinding("<Gamepad>/dpad");

            InputAction submit = uiMap.AddAction("Submit", InputActionType.Button);
            submit.AddBinding("<Keyboard>/enter");
            submit.AddBinding("<Keyboard>/numpadEnter");
            submit.AddBinding("<Gamepad>/buttonSouth");

            InputAction cancel = uiMap.AddAction("Cancel", InputActionType.Button);
            cancel.AddBinding("<Keyboard>/escape");
            cancel.AddBinding("<Gamepad>/buttonEast");

            InputAction point = uiMap.AddAction("Point", InputActionType.PassThrough);
            point.expectedControlType = "Vector2";
            point.AddBinding("<Mouse>/position");
            point.AddBinding("<Pen>/position");

            InputAction click = uiMap.AddAction("Click", InputActionType.PassThrough);
            click.expectedControlType = "Button";
            click.AddBinding("<Mouse>/leftButton");
            click.AddBinding("<Pen>/tip");

            InputAction rightClick = uiMap.AddAction("RightClick", InputActionType.PassThrough);
            rightClick.expectedControlType = "Button";
            rightClick.AddBinding("<Mouse>/rightButton");

            InputAction middleClick = uiMap.AddAction("MiddleClick", InputActionType.PassThrough);
            middleClick.expectedControlType = "Button";
            middleClick.AddBinding("<Mouse>/middleButton");

            InputAction scrollWheel = uiMap.AddAction("ScrollWheel", InputActionType.PassThrough);
            scrollWheel.expectedControlType = "Vector2";
            scrollWheel.AddBinding("<Mouse>/scroll");

            InputAction trackedPos = uiMap.AddAction("TrackedDevicePosition", InputActionType.PassThrough);
            trackedPos.expectedControlType = "Vector3";
            trackedPos.AddBinding("<XRController>/devicePosition");

            InputAction trackedRot = uiMap.AddAction("TrackedDeviceOrientation", InputActionType.PassThrough);
            trackedRot.expectedControlType = "Quaternion";
            trackedRot.AddBinding("<XRController>/deviceRotation");

            uiModule.actionsAsset = runtimeAsset;
            uiModule.move = CreateRef(navigate);
            uiModule.submit = CreateRef(submit);
            uiModule.cancel = CreateRef(cancel);
            uiModule.point = CreateRef(point);
            uiModule.leftClick = CreateRef(click);
            uiModule.rightClick = CreateRef(rightClick);
            uiModule.middleClick = CreateRef(middleClick);
            uiModule.scrollWheel = CreateRef(scrollWheel);
            uiModule.trackedDevicePosition = CreateRef(trackedPos);
            uiModule.trackedDeviceOrientation = CreateRef(trackedRot);

            runtimeAsset.Enable();
        }

        InputActionReference CreateRef(InputAction action)
        {
            InputActionReference reference = InputActionReference.Create(action);
            reference.hideFlags = HideFlags.DontSave;
            createdReferences.Add(reference);
            return reference;
        }
    }
}
