using UnityEngine;

namespace Cadence
{
    /// <summary>
    /// Zero-dependency 3rd-person orbit camera tailored for <see cref="CadenceCharacterController"/>.
    /// Reads <see cref="CadenceInputReader.LookInput"/>, dynamically lowers for crouch/crawl/slide,
    /// shifts shoulder away from wall-run walls, adds speed FOV kick + Dutch roll + landing thud,
    /// and uses asymmetric fast-in / slow-out sphere-cast collision recovery.
    /// </summary>
    [DefaultExecutionOrder(250)]
    [AddComponentMenu("Cadence/Cadence Orbit Camera")]
    public class CadenceOrbitCamera : MonoBehaviour
    {
        [Header("Target")]
        [Tooltip("Character controller to follow. Auto-detected if left empty.")]
        public CadenceCharacterController targetController;

        [Tooltip("Optional Camera component for dynamic FOV kick. Defaults to GetComponent<Camera>().")]
        public Camera targetCamera;

        [Header("Orbit & Sensitivity")]
        [Range(0.02f, 2f)] public float lookSensitivity = 0.18f;
        [Range(-80f, 0f)] public float minPitch = -35f;
        [Range(10f, 85f)] public float maxPitch = 70f;
        [Tooltip("Lock and hide cursor automatically in Play Mode.")]
        public bool lockCursorOnPlay = true;

        [Header("Framing & Shoulder Offset")]
        [Range(1.5f, 10f)] public float followDistance = 4.2f;
        [Range(-2f, 2f)] public float defaultShoulderOffset = 0.45f;
        [Tooltip("Extra lateral shift away from the wall during wall-runs so the wall doesn't block the screen.")]
        [Range(0f, 1.5f)] public float wallRunShoulderPush = 0.45f;
        [Tooltip("Vertical offset from the character's current capsule top down to the pivot point.")]
        [Range(-0.5f, 0.5f)] public float pivotTopOffset = -0.18f;
        [Range(2f, 25f)] public float pivotSmoothSpeed = 14f;

        [Header("Dynamic Feel (FOV, Roll & Landing Thud)")]
        public float baseFov = 60f;
        [Range(0f, 25f)] public float maxSpeedFovBoost = 10f;
        [Range(0f, 20f)] public float wallRunFovBoost = 6f;
        [Range(0f, 1.5f)] public float dutchRollScale = 0.85f;
        [Range(2f, 20f)] public float feelSmoothSpeed = 10f;
        [Range(0f, 0.5f)] public float landingThudAmount = 0.14f;

        [Header("Collision (Asymmetric Fast-In / Slow-Out)")]
        public LayerMask collisionMask = ~0;
        [Range(0.08f, 0.5f)] public float collisionRadius = 0.22f;
        [Range(5f, 50f)] public float collisionInSpeed = 30f;
        [Range(1f, 20f)] public float collisionOutSpeed = 6f;

        private CadenceInputReader inputReader;
        private CadenceKinematicMotor motor;

        private float yaw;
        private float pitch = 12f;
        private float currentDistance;
        private float currentShoulder;
        private float currentFov;
        private float currentRoll;
        private float currentPivotHeight;
        private float landingDipOffset;
        private bool wasGrounded = true;
        private float lastAirVerticalSpeed;

        private void Awake()
        {
            if (targetCamera == null) targetCamera = GetComponent<Camera>();
            if (targetCamera != null && baseFov <= 0f) baseFov = targetCamera.fieldOfView;

            ResolveTarget();
            currentDistance = followDistance;
            currentShoulder = defaultShoulderOffset;
            currentFov = baseFov;

            if (targetController != null)
            {
                yaw = targetController.transform.eulerAngles.y;
                currentPivotHeight = motor != null ? motor.CurrentHeight + pivotTopOffset : 1.6f;
                // Auto-wire cameraTransform so movement is automatically camera-relative!
                if (targetController.cameraTransform == null)
                {
                    targetController.cameraTransform = transform;
                }
            }
        }

        private void Start()
        {
            if (lockCursorOnPlay && Application.isPlaying)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void LateUpdate()
        {
            if (targetController == null)
            {
                ResolveTarget();
                if (targetController == null) return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Update yaw & pitch from CadenceInputReader.
            if (inputReader != null)
            {
                Vector2 look = inputReader.LookInput;
                yaw += look.x * lookSensitivity;
                pitch = Mathf.Clamp(pitch - look.y * lookSensitivity, minPitch, maxPitch);
            }

            // Detect landing impact for a subtle vertical camera thud.
            bool grounded = targetController.IsGrounded;
            if (!grounded)
            {
                lastAirVerticalSpeed = Mathf.Min(lastAirVerticalSpeed, targetController.WorldVelocity.y);
            }
            else if (!wasGrounded && grounded)
            {
                float impact = Mathf.Clamp01(Mathf.Abs(lastAirVerticalSpeed) / 14f);
                landingDipOffset = -landingThudAmount * impact;
                lastAirVerticalSpeed = 0f;
            }
            wasGrounded = grounded;
            landingDipOffset = Mathf.Lerp(landingDipOffset, 0f, 10f * dt);

            // Smooth pivot height as the capsule shrinks during crouch / crawl / slide.
            float targetHeight = (motor != null ? motor.CurrentHeight : 1.8f) + pivotTopOffset;
            currentPivotHeight = Mathf.Lerp(currentPivotHeight, targetHeight, pivotSmoothSpeed * dt);

            // Push shoulder away from the active wall during wall-runs.
            float wallPush = targetController.MoveState == CadenceMoveState.WallRunning
                ? -targetController.ActiveWallSide * wallRunShoulderPush
                : 0f;
            currentShoulder = Mathf.Lerp(currentShoulder, defaultShoulderOffset + wallPush, feelSmoothSpeed * dt);

            // Dutch roll from wall-run lean signal.
            float targetRoll = targetController.WallLeanAngle * dutchRollScale;
            currentRoll = Mathf.Lerp(currentRoll, targetRoll, feelSmoothSpeed * dt);

            // Compute pivot & desired camera boom position.
            Quaternion orbitRot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 pivot = targetController.transform.position
                            + Vector3.up * (currentPivotHeight + landingDipOffset)
                            + orbitRot * (Vector3.right * currentShoulder);

            Vector3 desiredOffset = orbitRot * (Vector3.back * followDistance);
            float targetDist = followDistance;

            if (Physics.SphereCast(
                pivot,
                collisionRadius,
                desiredOffset.normalized,
                out RaycastHit hit,
                followDistance,
                collisionMask,
                QueryTriggerInteraction.Ignore))
            {
                targetDist = Mathf.Max(0.35f, hit.distance - 0.05f);
            }

            float distSpeed = targetDist < currentDistance ? collisionInSpeed : collisionOutSpeed;
            currentDistance = Mathf.Lerp(currentDistance, targetDist, distSpeed * dt);

            transform.position = pivot + desiredOffset.normalized * currentDistance;
            transform.rotation = Quaternion.Euler(pitch, yaw, currentRoll);

            // Dynamic FOV kick based on speed and wall-running/sliding.
            if (targetCamera != null)
            {
                float speed = targetController.WorldVelocity.magnitude;
                float speedRatio = Mathf.Clamp01((speed - targetController.walkSpeed) / Mathf.Max(1f, targetController.sprintSpeed - targetController.walkSpeed + 2f));
                float extra = speedRatio * maxSpeedFovBoost;
                if (targetController.MoveState == CadenceMoveState.WallRunning || targetController.MoveState == CadenceMoveState.Sliding)
                {
                    extra += wallRunFovBoost;
                }
                currentFov = Mathf.Lerp(currentFov, baseFov + extra, feelSmoothSpeed * dt);
                targetCamera.fieldOfView = currentFov;
            }
        }

        private void ResolveTarget()
        {
            if (targetController == null)
            {
                targetController = FindAnyObjectByType<CadenceCharacterController>(FindObjectsInactive.Exclude);
            }
            if (targetController != null)
            {
                inputReader = targetController.GetComponent<CadenceInputReader>();
                motor = targetController.GetComponent<CadenceKinematicMotor>();
            }
        }
    }
}
