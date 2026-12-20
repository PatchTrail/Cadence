using UnityEngine;

namespace Cadence
{
    /// <summary>
    /// Analytic two-bone Foot IK solver running in <c>LateUpdate</c> after PlayableGraph evaluation.
    /// Unlike <c>OnAnimatorIK</c>, this works reliably on PlayableGraph-only Animators with no
    /// Animator Controller AND supports child model hierarchies (e.g., <c>Vex_Model</c>).
    /// Preserves animated foot lift during swing phase and supports wall-normal foot sticking on wall-runs.
    /// </summary>
    [DefaultExecutionOrder(300)]
    [AddComponentMenu("Cadence/Cadence Foot IK")]
    public class CadenceFootIK : MonoBehaviour
    {
        [Header("Animator Reference")]
        [Tooltip("Optional explicit Animator (same GameObject or child). Auto-detected if empty.")]
        public Animator targetAnimator;

        [Header("Activation")]
        [Tooltip("Enable/disable procedural two-bone Foot IK.")]
        public bool enableFootIK = true;

        [Tooltip("Master IK weight multiplier [0..1].")]
        [Range(0f, 1f)]
        public float ikWeight = 1f;

        [Tooltip("World layers feet can stick to.")]
        public LayerMask groundMask = ~0;

        [Header("Raycasting")]
        [Tooltip("Distance above/away from each foot bone where the probe ray begins.")]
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

        private Animator animator;
        private Transform leftUpperLeg, leftLowerLeg, leftFoot;
        private Transform rightUpperLeg, rightLowerLeg, rightFoot;
        private bool bonesCached;

        private float currentWeight;
        private Vector3 probeDirection = Vector3.down;
        private float targetWeight = 1f;

        private void Awake()
        {
            ResolveAnimatorAndBones();
        }

        /// <summary>
        /// Updates the active surface probe direction and target weight (called by <see cref="CadenceCharacterController"/>).
        /// For example, pass <c>-wallNormal</c> while wall-running so feet plant against the wall.
        /// </summary>
        public void SetSurfaceMode(Vector3 surfaceDownDirection, float desiredWeight)
        {
            probeDirection = surfaceDownDirection.sqrMagnitude > 1e-5f
                ? surfaceDownDirection.normalized
                : Vector3.down;
            targetWeight = Mathf.Clamp01(desiredWeight);
        }

        private void LateUpdate()
        {
            if (!bonesCached)
            {
                ResolveAnimatorAndBones();
                if (!bonesCached) return;
            }

            float goal = enableFootIK ? targetWeight * ikWeight : 0f;
            currentWeight = Mathf.MoveTowards(currentWeight, goal, weightBlendSpeed * Time.deltaTime);
            if (currentWeight <= 0.005f)
            {
                return;
            }

            SolveLeg(leftUpperLeg, leftLowerLeg, leftFoot);
            SolveLeg(rightUpperLeg, rightLowerLeg, rightFoot);
        }

        private void SolveLeg(Transform hip, Transform knee, Transform foot)
        {
            if (hip == null || knee == null || foot == null) return;

            Vector3 origin = foot.position - probeDirection * rayStartHeight;
            if (!Physics.Raycast(origin, probeDirection, out RaycastHit hit, rayStartHeight + rayLength, groundMask, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            // Preserve animated foot lift so swing-phase feet still clear the ground.
            float lift = footHeightOffset;
            if (probeDirection.y < -0.7f)
            {
                float footHeightAboveRoot = Vector3.Dot(foot.position - transform.position, -probeDirection);
                lift = Mathf.Max(footHeightOffset, footHeightAboveRoot);
            }

            Vector3 targetPos = hit.point + hit.normal * lift;
            Vector3 blendedTarget = Vector3.Lerp(foot.position, targetPos, currentWeight);

            SolveTwoBoneIK(hip, knee, foot, blendedTarget);

            // Align foot rotation smoothly toward the surface normal.
            Quaternion alignDelta = Quaternion.FromToRotation(-probeDirection, hit.normal);
            foot.rotation = Quaternion.Slerp(foot.rotation, alignDelta * foot.rotation, currentWeight);
        }

        /// <summary>
        /// Analytic law-of-cosines two-bone IK solver adjusting hip and knee rotations cleanly.
        /// </summary>
        private static void SolveTwoBoneIK(Transform hip, Transform knee, Transform foot, Vector3 targetPos)
        {
            Vector3 hipPos = hip.position;
            Vector3 kneePos = knee.position;
            Vector3 footPos = foot.position;

            float upperLen = Vector3.Distance(hipPos, kneePos);
            float lowerLen = Vector3.Distance(kneePos, footPos);
            float maxReach = Mathf.Max(0.01f, upperLen + lowerLen - 0.005f);
            float minReach = Mathf.Abs(upperLen - lowerLen) + 0.005f;

            Vector3 toTarget = targetPos - hipPos;
            float dist = Mathf.Clamp(toTarget.magnitude, minReach, maxReach);
            if (dist <= 1e-4f) return;

            Vector3 currentToFoot = footPos - hipPos;
            if (currentToFoot.sqrMagnitude <= 1e-6f) return;

            // Rotate the whole leg plane so the hip-to-foot axis aims at the target.
            Quaternion aimDelta = Quaternion.FromToRotation(currentToFoot.normalized, toTarget.normalized);
            hip.rotation = aimDelta * hip.rotation;

            // Recompute knee bend angle using law of cosines.
            float cosAngle = Mathf.Clamp(
                (upperLen * upperLen + lowerLen * lowerLen - dist * dist) / (2f * upperLen * lowerLen),
                -1f, 1f);
            float desiredKneeAngle = Mathf.Acos(cosAngle) * Mathf.Rad2Deg;

            Vector3 thighDir = (knee.position - hip.position).normalized;
            Vector3 shinDir = (foot.position - knee.position).normalized;
            float currentKneeAngle = Vector3.Angle(-thighDir, shinDir);
            float angleDiff = desiredKneeAngle - currentKneeAngle;

            Vector3 bendAxis = Vector3.Cross(thighDir, shinDir);
            if (bendAxis.sqrMagnitude > 1e-6f && Mathf.Abs(angleDiff) > 0.01f)
            {
                knee.rotation = Quaternion.AngleAxis(-angleDiff, bendAxis.normalized) * knee.rotation;
            }
        }

        private void ResolveAnimatorAndBones()
        {
            if (targetAnimator != null)
            {
                animator = targetAnimator;
            }
            else
            {
                animator = GetComponent<Animator>();
                if (animator == null)
                {
                    animator = GetComponentInChildren<Animator>();
                }
            }

            if (animator == null || !animator.isHuman)
            {
                bonesCached = false;
                return;
            }

            leftUpperLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            leftLowerLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightUpperLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            rightLowerLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);

            bonesCached = leftUpperLeg != null && leftLowerLeg != null && leftFoot != null
                       && rightUpperLeg != null && rightLowerLeg != null && rightFoot != null;
        }
    }
}
