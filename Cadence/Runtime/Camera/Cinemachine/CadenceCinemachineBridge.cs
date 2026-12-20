#if CADENCE_HAS_CINEMACHINE
using Unity.Cinemachine;
using UnityEngine;

namespace Cadence.Cinemachine
{
    /// <summary>
    /// Optional Cinemachine 3.x bridge that feeds <see cref="CadenceCharacterController"/> signals
    /// into a <see cref="CinemachineCamera"/>: Dutch roll during wall-runs, dynamic FOV kick from speed,
    /// shoulder offset shift away from the active wall, and crouch/slide height tracking.
    /// Automatically activates when <c>com.unity.cinemachine</c> 3.0+ is installed in the project.
    /// </summary>
    [AddComponentMenu("Cadence/Cadence Cinemachine Bridge")]
    public class CadenceCinemachineBridge : MonoBehaviour
    {
        [Header("References")]
        public CadenceCharacterController characterController;
        public CinemachineCamera cinemachineCamera;

        [Header("FOV & Dutch Roll")]
        public float baseFov = 60f;
        [Range(0f, 25f)] public float maxSpeedFovBoost = 10f;
        [Range(0f, 20f)] public float wallRunFovBoost = 6f;
        [Range(0f, 1.5f)] public float dutchRollScale = 0.85f;
        [Range(2f, 20f)] public float smoothSpeed = 10f;

        [Header("Third-Person Follow Offset (Optional)")]
        [Range(-2f, 2f)] public float baseShoulderOffset = 0.45f;
        [Range(0f, 1.5f)] public float wallRunShoulderPush = 0.45f;
        [Range(-0.5f, 0.5f)] public float pivotTopOffset = -0.18f;

        private CinemachineThirdPersonFollow thirdPersonFollow;
        private CadenceKinematicMotor motor;
        private float currentFov;
        private float currentDutch;
        private float currentShoulderX;
        private float currentShoulderY;

        private void Awake()
        {
            if (cinemachineCamera == null) cinemachineCamera = GetComponent<CinemachineCamera>();
            if (characterController == null) characterController = FindAnyObjectByType<CadenceCharacterController>(FindObjectsInactive.Exclude);
            if (characterController != null) motor = characterController.GetComponent<CadenceKinematicMotor>();
            if (cinemachineCamera != null)
            {
                thirdPersonFollow = cinemachineCamera.GetComponent<CinemachineThirdPersonFollow>();
                baseFov = cinemachineCamera.Lens.FieldOfView;
            }

            currentFov = baseFov;
            currentShoulderX = baseShoulderOffset;
            currentShoulderY = motor != null ? motor.CurrentHeight + pivotTopOffset : 1.6f;
        }

        private void LateUpdate()
        {
            if (characterController == null || cinemachineCamera == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Dynamic FOV & Dutch roll.
            float speed = characterController.WorldVelocity.magnitude;
            float speedRatio = Mathf.Clamp01((speed - characterController.walkSpeed) / Mathf.Max(1f, characterController.sprintSpeed - characterController.walkSpeed + 2f));
            float fovBoost = speedRatio * maxSpeedFovBoost;
            if (characterController.MoveState == CadenceMoveState.WallRunning || characterController.MoveState == CadenceMoveState.Sliding)
            {
                fovBoost += wallRunFovBoost;
            }

            currentFov = Mathf.Lerp(currentFov, baseFov + fovBoost, smoothSpeed * dt);
            currentDutch = Mathf.Lerp(currentDutch, characterController.WallLeanAngle * dutchRollScale, smoothSpeed * dt);

            var lens = cinemachineCamera.Lens;
            lens.FieldOfView = currentFov;
            lens.Dutch = currentDutch;
            cinemachineCamera.Lens = lens;

            // Smooth shoulder & height offset for CinemachineThirdPersonFollow.
            if (thirdPersonFollow != null)
            {
                float wallPush = characterController.MoveState == CadenceMoveState.WallRunning
                    ? -characterController.ActiveWallSide * wallRunShoulderPush
                    : 0f;
                float targetHeight = (motor != null ? motor.CurrentHeight : 1.8f) + pivotTopOffset;

                currentShoulderX = Mathf.Lerp(currentShoulderX, baseShoulderOffset + wallPush, smoothSpeed * dt);
                currentShoulderY = Mathf.Lerp(currentShoulderY, targetHeight, smoothSpeed * dt);

                Vector3 offset = thirdPersonFollow.ShoulderOffset;
                offset.x = currentShoulderX;
                offset.y = currentShoulderY;
                thirdPersonFollow.ShoulderOffset = offset;
            }
        }
    }
}
#endif
