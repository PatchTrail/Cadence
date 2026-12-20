using UnityEngine;
using UnityEngine.InputSystem;

namespace Cadence
{
    /// <summary>
    /// Clean Unity Input System 6.7 input bridge for <see cref="CadenceCharacterController"/>.
    /// Works out of the box with sensible defaults (WASD, Mouse, Space, Shift, C/Ctrl, E)
    /// and optionally accepts an <see cref="InputActionAsset"/> for custom project rebinding.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [AddComponentMenu("Cadence/Cadence Input Reader")]
    public class CadenceInputReader : MonoBehaviour
    {
        [Header("Optional InputActionAsset Override")]
        [Tooltip("Assign your own InputActionAsset (action names: Move, Look, Jump, Sprint, Crouch, Climb) to override defaults.")]
        public InputActionAsset customActions;

        [Header("Keyboard Defaults (Used When No Asset Is Assigned)")]
        public Key jumpKey = Key.Space;
        public Key sprintKey = Key.LeftShift;
        public Key crouchSlideKey = Key.C;
        public Key climbInteractKey = Key.E;

        public Vector2 MoveInput { get; private set; }
        public Vector2 LookInput { get; private set; }
        public bool SprintHeld { get; private set; }
        public bool CrouchHeld { get; private set; }
        public bool ClimbHeld { get; private set; }

        private bool jumpBuffered;
        private bool crouchPressedThisFrame;

        private InputAction moveAction;
        private InputAction lookAction;
        private InputAction jumpAction;
        private InputAction sprintAction;
        private InputAction crouchAction;
        private InputAction climbAction;

        private void OnEnable()
        {
            BindActions();
        }

        private void OnDisable()
        {
            UnbindActions();
        }

        private void Update()
        {
            if (customActions != null)
            {
                MoveInput = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
                LookInput = lookAction != null ? lookAction.ReadValue<Vector2>() : Vector2.zero;
                SprintHeld = sprintAction != null && sprintAction.IsPressed();
                CrouchHeld = crouchAction != null && crouchAction.IsPressed();
                ClimbHeld = climbAction != null && climbAction.IsPressed();
                if (jumpAction != null && jumpAction.WasPressedThisFrame()) jumpBuffered = true;
                if (crouchAction != null && crouchAction.WasPressedThisFrame()) crouchPressedThisFrame = true;
                return;
            }

            // Built-in Unity Input System keyboard fallback — zero asset setup required!
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (kb != null)
            {
                float x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f)
                        - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
                float y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f)
                        - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
                Vector2 raw = new Vector2(x, y);
                MoveInput = raw.sqrMagnitude > 1f ? raw.normalized : raw;

                SprintHeld = kb[sprintKey].isPressed;
                CrouchHeld = kb[crouchSlideKey].isPressed || kb.leftCtrlKey.isPressed;
                ClimbHeld = kb[climbInteractKey].isPressed;

                if (kb[jumpKey].wasPressedThisFrame) jumpBuffered = true;
                if (kb[crouchSlideKey].wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame)
                {
                    crouchPressedThisFrame = true;
                }
            }
            else
            {
                MoveInput = Vector2.zero;
                SprintHeld = false;
                CrouchHeld = false;
                ClimbHeld = false;
            }

            LookInput = mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
        }

        /// <summary>
        /// Consumes a buffered jump press (returns true once per press).
        /// </summary>
        public bool ConsumeJumpPressed()
        {
            if (!jumpBuffered) return false;
            jumpBuffered = false;
            return true;
        }

        /// <summary>
        /// Consumes a crouch/slide tap press (returns true once per press).
        /// </summary>
        public bool ConsumeCrouchPressed()
        {
            if (!crouchPressedThisFrame) return false;
            crouchPressedThisFrame = false;
            return true;
        }

        private void BindActions()
        {
            if (customActions == null) return;

            moveAction = customActions.FindAction("Move", false);
            lookAction = customActions.FindAction("Look", false);
            jumpAction = customActions.FindAction("Jump", false);
            sprintAction = customActions.FindAction("Sprint", false);
            crouchAction = customActions.FindAction("Crouch", false);
            climbAction = customActions.FindAction("Climb", false);

            moveAction?.Enable();
            lookAction?.Enable();
            jumpAction?.Enable();
            sprintAction?.Enable();
            crouchAction?.Enable();
            climbAction?.Enable();
        }

        private void UnbindActions()
        {
            moveAction?.Disable();
            lookAction?.Disable();
            jumpAction?.Disable();
            sprintAction?.Disable();
            crouchAction?.Disable();
            climbAction?.Disable();
        }
    }
}
