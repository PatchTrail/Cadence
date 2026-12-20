using UnityEngine;

namespace Cadence
{
    /// <summary>
    /// Lightweight <c>OnAnimatorIK</c> foot-sticking solver that aligns feet cleanly to slopes,
    /// stairs, and vertical walls during wall-runs.
    /// Automatically fades out smoothly while airborne or performing high-speed overrides.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    [AddComponentMenu("Cadence/Cadence Foot IK")]
    public class CadenceFootIK : MonoBehaviour
    {
        [Header("Activation")]
        [Tooltip("Enable/disable procedural foot IK placement.")]
        public bool enableFootIK = true;

        [Tooltip("Master IK weight multiplier [0..1].")]
        [Range(0f, 1f)]
        public float ikWeight = 1f;

        [Tooltip("World layers feet can stick to.")]
        public LayerMask groundMask = ~0;

        [Header("Raycasting")]
        [Tooltip("Height above each foot bone where the downward probe starts.")]
        [Range(0.1f, 1f)]
        public float rayStartHeight = 0.45f;

        [Tooltip("Maximum probe distance past the foot bone.")]
        [Range(0.1f, 1.5f)]
        public float rayLength = 0.85f;

        [Tooltip("Vertical offset from hit surface to ankle bone (matches sole thickness).")]
        [Range(-0.1f, 0.3f)]
        public float footHeightOffset = 0.08f;

        [Header("Smoothing")]
        [Tooltip("How fast IK weights fade in/out when transitioning between ground, wall, and air.")]
        [Range(1f, 25f)]
        public float weightBlendSpeed = 12f;

        [Tooltip("Maximum pelvis drop when one foot stands lower than the other (stairs/slopes).")]
        [Range(0f, 0.5f)]
        public float maxPelvisDrop = 0.28f;

        private Animator animator;
        private float currentWeight;
        private Vector3 probeDirection = Vector3.down;
        private float targetWeight = 1f;
        private bool ikCallbackSeen;
        private int framesWaited;

        /// <summary>True once Unity has actually invoked OnAnimatorIK on this Animator.</summary>
        public bool IsReceivingIKCallbacks => ikCallbackSeen;

        private void Awake()
        {
            animator = GetComponent<Animator>();
        }

        private void Update()
        {
            // OnAnimatorIK is only invoked for Animator Controller layers with "IK Pass" enabled and may
            // never fire when the Animator is driven purely by a PlayableGraph. Fail loudly, not silently.
            if (!ikCallbackSeen && enableFootIK && framesWaited >= 0 && ++framesWaited >= 120)
            {
                framesWaited = -1;
                Debug.LogWarning("[Cadence] CadenceFootIK has not received OnAnimatorIK after 120 frames, so Foot IK is inactive. " +
                                 "Unity only calls OnAnimatorIK for Animator Controller layers with 'IK Pass' enabled; " +
                                 "a PlayableGraph-only Animator may never receive it.", this);
            }
        }

        /// <summary>
        /// Updates the active surface probe direction and target weight (called by <see cref="CadenceCharacterController"/>).
        /// For example, pass <c>-wallNormal</c> while wall-running so feet plant on the wall!
        /// </summary>
        public void SetSurfaceMode(Vector3 surfaceDownDirection, float desiredWeight)
        {
            probeDirection = surfaceDownDirection.sqrMagnitude > 1e-5f
                ? surfaceDownDirection.normalized
                : Vector3.down;
            targetWeight = Mathf.Clamp01(desiredWeight);
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (animator == null || !animator.isHuman)
            {
                return;
            }

            ikCallbackSeen = true;

            float goal = enableFootIK ? targetWeight * ikWeight : 0f;
            currentWeight = Mathf.MoveTowards(currentWeight, goal, weightBlendSpeed * Time.deltaTime);

            if (currentWeight <= 0.005f)
            {
                animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0f);
                animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, 0f);
                animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0f);
                animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, 0f);
                return;
            }

            float leftDrop = SolveFoot(AvatarIKGoal.LeftFoot, HumanBodyBones.LeftFoot, out bool leftHit);
            float rightDrop = SolveFoot(AvatarIKGoal.RightFoot, HumanBodyBones.RightFoot, out bool rightHit);

            // Slightly lower the body pelvis only when probing downward on uneven ground/stairs.
            if (probeDirection.y < -0.7f && (leftHit || rightHit))
            {
                float drop = Mathf.Max(leftDrop, rightDrop);
                drop = Mathf.Clamp(drop, 0f, maxPelvisDrop);
                animator.bodyPosition += Vector3.down * (drop * currentWeight * 0.65f);
            }
        }

        private float SolveFoot(AvatarIKGoal goal, HumanBodyBones bone, out bool didHit)
        {
            Transform footBone = animator.GetBoneTransform(bone);
            if (footBone == null)
            {
                didHit = false;
                animator.SetIKPositionWeight(goal, 0f);
                animator.SetIKRotationWeight(goal, 0f);
                return 0f;
            }

            Vector3 origin = footBone.position - probeDirection * rayStartHeight;
            if (Physics.Raycast(origin, probeDirection, out RaycastHit hit, rayStartHeight + rayLength, groundMask, QueryTriggerInteraction.Ignore))
            {
                didHit = true;
                // Keep the animated foot lift so swing-phase feet still leave the ground; only the
                // difference between the animated ground plane and the real ground is corrected.
                float lift = footHeightOffset;
                if (probeDirection.y < -0.7f)
                {
                    lift = Mathf.Max(footHeightOffset, Vector3.Dot(footBone.position - transform.position, -probeDirection));
                }
                Vector3 targetPos = hit.point + hit.normal * lift;
                Quaternion currentRot = animator.GetIKRotation(goal);
                Quaternion alignRot = Quaternion.FromToRotation(-probeDirection, hit.normal) * currentRot;

                animator.SetIKPositionWeight(goal, currentWeight);
                animator.SetIKRotationWeight(goal, currentWeight);
                animator.SetIKPosition(goal, targetPos);
                animator.SetIKRotation(goal, alignRot);

                float drop = Vector3.Dot(footBone.position - targetPos, -probeDirection);
                return Mathf.Max(0f, drop);
            }

            didHit = false;
            animator.SetIKPositionWeight(goal, 0f);
            animator.SetIKRotationWeight(goal, 0f);
            return 0f;
        }
    }
}
