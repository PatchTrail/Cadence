using UnityEngine;

namespace Cadence
{
    /// <summary>
    /// Procedural parkour animation layer running in <c>LateUpdate</c> after PlayableGraph evaluation.
    /// Adds wall-run feel even with basic Run/Jump clips:
    /// <list type="bullet">
    ///   <item>Outward body tilt/roll away from the active wall</item>
    ///   <item>Inside hand-on-wall two-bone arm IK with flat palm orientation and optional finger splay</item>
    ///   <item>Outside arm counter-balance spread</item>
    ///   <item>Dynamic landing pelvis squash &amp; spring recovery proportional to vertical fall speed</item>
    /// </list>
    /// Works reliably on PlayableGraph-only Animators and child model rigs (e.g., <c>Vex_Model</c>).
    /// </summary>
    [DefaultExecutionOrder(320)]
    [AddComponentMenu("Cadence/Cadence Procedural Parkour")]
    public class CadenceProceduralParkour : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Character controller supplying MoveState, ActiveWallNormal, ActiveWallSide, and WorldVelocity.")]
        public CadenceCharacterController characterController;

        [Tooltip("Optional explicit Animator (same GameObject or child model). Auto-detected if empty.")]
        public Animator targetAnimator;

        [Header("Wall-Run Body Lean")]
        [Tooltip("Outward lean angle in degrees applied to the visual model root during wall-runs.")]
        [Range(0f, 35f)] public float wallBodyLeanDegrees = 20f;
        [Range(2f, 25f)] public float leanBlendSpeed = 12f;

        [Header("Inside Hand-on-Wall IK")]
        [Tooltip("Enable procedural two-bone arm IK bracing the inside hand against the wall during wall-runs.")]
        public bool enableWallHandIK = true;
        [Tooltip("Master blend weight for the wall hand IK.")]
        [Range(0f, 1f)] public float handIKWeight = 1f;
        [Tooltip("Distance from the wall hit surface to the palm bone (prevents clipping).")]
        [Range(0.01f, 0.12f)] public float palmSurfaceOffset = 0.04f;
        [Tooltip("Maximum ray distance from the shoulder toward the wall.")]
        [Range(0.4f, 1.8f)] public float handRayDistance = 1.05f;
        [Tooltip("Forward reach bias along the wall run direction so the hand braces slightly ahead.")]
        [Range(-0.3f, 0.5f)] public float handForwardBias = 0.18f;
        [Tooltip("Vertical offset relative to the shoulder while bracing on the wall.")]
        [Range(-0.3f, 0.4f)] public float handVerticalOffset = 0.06f;
        [Tooltip("Layers considered solid walls for hand placement.")]
        public LayerMask wallMask = ~0;
        [Range(2f, 25f)] public float handBlendSpeed = 10f;

        [Header("Finger Splay (Open Palm on Wall)")]
        [Tooltip("Slightly opens the proximal finger bones of the bracing hand so it reads as an open palm.")]
        public bool enableFingerSplay = true;
        [Range(0f, 35f)] public float fingerSplayDegrees = 16f;

        [Header("Outside Arm Counter-Balance")]
        [Tooltip("Subtle outward spread angle applied to the free arm during wall-runs.")]
        [Range(0f, 45f)] public float outsideArmSpreadDegrees = 22f;

        [Header("Landing Squash & Recovery")]
        [Tooltip("Enable brief downward hip dip when landing from a fall or wall-jump.")]
        public bool enableLandingSquash = true;
        [Tooltip("Maximum pelvis drop in meters for a heavy landing.")]
        [Range(0f, 0.4f)] public float maxLandingDip = 0.18f;
        [Tooltip("Downward speed (m/s) that produces maximum landing dip.")]
        [Range(3f, 25f)] public float heavyLandingSpeed = 12f;
        [Range(3f, 25f)] public float landingRecoverySpeed = 9f;

        private Animator animator;
        private Transform modelRoot;
        private Transform hips;
        private Transform leftUpperArm, leftLowerArm, leftHand;
        private Transform rightUpperArm, rightLowerArm, rightHand;
        private Transform[] leftFingerProximal = new Transform[4];
        private Transform[] rightFingerProximal = new Transform[4];
        private bool bonesCached;

        private float currentBodyLean;
        private float currentHandWeight;
        private float currentLandingDip;
        private bool wasGrounded = true;
        private float lastAirVerticalSpeed;

        private void Awake()
        {
            if (characterController == null) characterController = GetComponent<CadenceCharacterController>();
            ResolveAnimatorAndBones();
        }

        private void LateUpdate()
        {
            if (characterController == null) return;
            if (!bonesCached)
            {
                ResolveAnimatorAndBones();
                if (!bonesCached) return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            bool isWallRunning = characterController.MoveState == CadenceMoveState.WallRunning;
            int wallSide = characterController.ActiveWallSide; // -1 = left wall, +1 = right wall
            Vector3 wallNormal = characterController.ActiveWallNormal;

            UpdateBodyLean(dt, isWallRunning, wallSide);
            UpdateLandingSquash(dt);
            UpdateWallArms(dt, isWallRunning, wallSide, wallNormal);
        }

        private void UpdateBodyLean(float dt, bool isWallRunning, int wallSide)
        {
            // Lean outward away from the wall (+wallSide tilts opposite when wall is on the right).
            float targetLean = isWallRunning ? wallSide * wallBodyLeanDegrees : 0f;
            currentBodyLean = Mathf.MoveTowards(currentBodyLean, targetLean, leanBlendSpeed * 5f * dt);

            if (modelRoot != null && modelRoot != transform && Mathf.Abs(currentBodyLean) > 0.01f)
            {
                Vector3 euler = modelRoot.localEulerAngles;
                euler.z = currentBodyLean;
                modelRoot.localEulerAngles = euler;
            }
            else if (modelRoot != null && modelRoot != transform)
            {
                Vector3 euler = modelRoot.localEulerAngles;
                euler.z = 0f;
                modelRoot.localEulerAngles = euler;
            }
        }

        private void UpdateLandingSquash(float dt)
        {
            if (!enableLandingSquash || hips == null) return;

            bool grounded = characterController.IsGrounded;
            if (!grounded)
            {
                lastAirVerticalSpeed = Mathf.Min(lastAirVerticalSpeed, characterController.WorldVelocity.y);
            }
            else if (!wasGrounded && grounded)
            {
                float impact = Mathf.Clamp01(Mathf.Abs(lastAirVerticalSpeed) / Mathf.Max(1f, heavyLandingSpeed));
                currentLandingDip = maxLandingDip * impact;
                lastAirVerticalSpeed = 0f;
            }
            wasGrounded = grounded;

            currentLandingDip = Mathf.MoveTowards(currentLandingDip, 0f, landingRecoverySpeed * maxLandingDip * dt * 2f);
            if (currentLandingDip > 0.001f)
            {
                hips.position += Vector3.down * currentLandingDip;
            }
        }

        private void UpdateWallArms(float dt, bool isWallRunning, int wallSide, Vector3 wallNormal)
        {
            float targetW = (isWallRunning && enableWallHandIK) ? handIKWeight : 0f;
            currentHandWeight = Mathf.MoveTowards(currentHandWeight, targetW, handBlendSpeed * dt);

            if (currentHandWeight <= 0.005f) return;

            // Choose inside arm (bracing the wall) and outside arm (counter-balance).
            bool wallOnRight = wallSide > 0;
            Transform inUpper = wallOnRight ? rightUpperArm : leftUpperArm;
            Transform inLower = wallOnRight ? rightLowerArm : leftLowerArm;
            Transform inHand = wallOnRight ? rightHand : leftHand;
            Transform[] inFingers = wallOnRight ? rightFingerProximal : leftFingerProximal;
            Transform outUpper = wallOnRight ? leftUpperArm : rightUpperArm;

            // 1. Inside hand-on-wall two-bone IK.
            if (inUpper != null && inLower != null && inHand != null && wallNormal.sqrMagnitude > 1e-4f)
            {
                Vector3 toWall = -wallNormal.normalized;
                Vector3 probeOrigin = inUpper.position
                                    + transform.forward * handForwardBias
                                    + Vector3.up * handVerticalOffset
                                    - toWall * 0.15f;

                if (Physics.Raycast(probeOrigin, toWall, out RaycastHit hit, handRayDistance + 0.15f, wallMask, QueryTriggerInteraction.Ignore))
                {
                    Vector3 targetPalmPos = hit.point + hit.normal * palmSurfaceOffset;
                    Vector3 blendedPos = Vector3.Lerp(inHand.position, targetPalmPos, currentHandWeight);
                    SolveTwoBoneIK(inUpper, inLower, inHand, blendedPos);

                    // Orient hand so fingers point up-and-forward along the wall plane, palm flat on the wall.
                    Vector3 fingersDir = Vector3.ProjectOnPlane(Vector3.up + transform.forward * 0.35f, hit.normal).normalized;
                    if (fingersDir.sqrMagnitude > 1e-4f)
                    {
                        Quaternion desiredHandRot = Quaternion.LookRotation(fingersDir, hit.normal);
                        inHand.rotation = Quaternion.Slerp(inHand.rotation, desiredHandRot, currentHandWeight);
                    }

                    // Optional open-palm finger splay so a clenched run fist relaxes against the wall.
                    if (enableFingerSplay && fingerSplayDegrees > 0.1f)
                    {
                        float splay = fingerSplayDegrees * currentHandWeight;
                        for (int f = 0; f < inFingers.Length; f++)
                        {
                            if (inFingers[f] != null)
                            {
                                float spreadSign = f - 1.5f;
                                inFingers[f].localRotation *= Quaternion.Euler(0f, spreadSign * splay * 0.45f, -splay * 0.35f);
                            }
                        }
                    }
                }
            }

            // 2. Outside arm counter-balance spread.
            if (outUpper != null && outsideArmSpreadDegrees > 0.1f)
            {
                float spread = outsideArmSpreadDegrees * currentHandWeight * (wallOnRight ? 1f : -1f);
                outUpper.rotation = Quaternion.AngleAxis(spread, transform.forward) * outUpper.rotation;
            }
        }

        private static void SolveTwoBoneIK(Transform upper, Transform lower, Transform tip, Vector3 targetPos)
        {
            Vector3 a = upper.position;
            Vector3 b = lower.position;
            Vector3 c = tip.position;

            float upperLen = Vector3.Distance(a, b);
            float lowerLen = Vector3.Distance(b, c);
            float maxReach = Mathf.Max(0.01f, upperLen + lowerLen - 0.005f);
            float minReach = Mathf.Abs(upperLen - lowerLen) + 0.005f;

            Vector3 toTarget = targetPos - a;
            float dist = Mathf.Clamp(toTarget.magnitude, minReach, maxReach);
            if (dist <= 1e-4f) return;

            Vector3 currentToTip = c - a;
            if (currentToTip.sqrMagnitude <= 1e-6f) return;

            Quaternion aimDelta = Quaternion.FromToRotation(currentToTip.normalized, toTarget.normalized);
            upper.rotation = aimDelta * upper.rotation;

            float cosAngle = Mathf.Clamp(
                (upperLen * upperLen + lowerLen * lowerLen - dist * dist) / (2f * upperLen * lowerLen),
                -1f, 1f);
            float desiredAngle = Mathf.Acos(cosAngle) * Mathf.Rad2Deg;

            Vector3 upperDir = (lower.position - upper.position).normalized;
            Vector3 lowerDir = (tip.position - lower.position).normalized;
            float currentAngle = Vector3.Angle(-upperDir, lowerDir);
            float diff = desiredAngle - currentAngle;

            Vector3 bendAxis = Vector3.Cross(upperDir, lowerDir);
            if (bendAxis.sqrMagnitude > 1e-6f && Mathf.Abs(diff) > 0.01f)
            {
                lower.rotation = Quaternion.AngleAxis(-diff, bendAxis.normalized) * lower.rotation;
            }
        }

        private void ResolveAnimatorAndBones()
        {
            animator = targetAnimator != null ? targetAnimator : GetComponent<Animator>();
            if (animator == null) animator = GetComponentInChildren<Animator>();

            if (animator == null || !animator.isHuman)
            {
                bonesCached = false;
                return;
            }

            modelRoot = animator.transform;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);

            leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            leftLowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);

            rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            rightLowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);

            leftFingerProximal[0] = animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
            leftFingerProximal[1] = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            leftFingerProximal[2] = animator.GetBoneTransform(HumanBodyBones.LeftRingProximal);
            leftFingerProximal[3] = animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal);

            rightFingerProximal[0] = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            rightFingerProximal[1] = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            rightFingerProximal[2] = animator.GetBoneTransform(HumanBodyBones.RightRingProximal);
            rightFingerProximal[3] = animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);

            bonesCached = leftUpperArm != null && leftLowerArm != null && leftHand != null
                       && rightUpperArm != null && rightLowerArm != null && rightHand != null;
        }
    }
}
