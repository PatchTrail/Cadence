using UnityEngine;

namespace Cadence
{
    /// <summary>
    /// Deterministic kinematic capsule motor using collide-and-slide sweeps (<see cref="Physics.CapsuleCast"/>).
    /// Consumes both code-driven velocity and Animator root motion deltas through the same collision sweep
    /// so slides, vaults, dodges, and climbs physically move the capsule with ZERO snap-back.
    /// </summary>
    [RequireComponent(typeof(CapsuleCollider))]
    [AddComponentMenu("Cadence/Cadence Kinematic Motor")]
    public class CadenceKinematicMotor : MonoBehaviour, ICadenceRootMotionReceiver
    {
        [Header("Capsule Dimensions")]
        [Tooltip("Standing capsule height in meters.")]
        [Min(0.8f)]
        public float standingHeight = 1.8f;

        [Tooltip("Crouching / crawling capsule height in meters.")]
        [Min(0.4f)]
        public float crouchHeight = 1.0f;

        [Tooltip("Sliding capsule height in meters.")]
        [Min(0.4f)]
        public float slideHeight = 0.85f;

        [Tooltip("Capsule collision radius in meters.")]
        [Min(0.1f)]
        public float radius = 0.35f;

        [Tooltip("How fast the capsule transitions between standing/crouch/slide heights.")]
        [Range(2f, 30f)]
        public float heightLerpSpeed = 12f;

        [Header("Collision & Grounding")]
        [Tooltip("Layers considered solid world geometry for grounding, walls, and ceilings.")]
        public LayerMask collisionMask = ~0;

        [Tooltip("Maximum walkable slope angle in degrees.")]
        [Range(15f, 75f)]
        public float maxSlopeAngle = 50f;

        [Tooltip("Small skin offset preventing the capsule from getting wedged inside surfaces.")]
        [Range(0.005f, 0.08f)]
        public float skinWidth = 0.025f;

        [Tooltip("Extra downward probe distance used to keep feet glued to slopes and stairs.")]
        [Range(0.02f, 0.5f)]
        public float groundSnapDistance = 0.25f;

        [Tooltip("Maximum number of collide-and-slide iterations per movement call.")]
        [Range(1, 6)]
        public int maxSlideBounces = 4;

        public CapsuleCollider Capsule { get; private set; }
        public bool IsGrounded { get; private set; }
        public Vector3 GroundNormal { get; private set; } = Vector3.up;
        public CadenceSurface GroundSurface { get; private set; }
        public float CurrentHeight { get; private set; }
        public Vector3 CurrentVelocity { get; private set; }

        private Vector3 pendingRootMotionDelta;
        private Quaternion pendingRootMotionRotation = Quaternion.identity;
        private float pendingRootMotionWeight;

        private void Awake()
        {
            Capsule = GetComponent<CapsuleCollider>();
            CurrentHeight = standingHeight;
            ApplyCapsuleHeight(CurrentHeight);
        }

        /// <summary>
        /// Queues root motion emitted by <see cref="CadenceAnimator"/> during <c>OnAnimatorMove</c>.
        /// Applied inside the next kinematic sweep so the capsule physically travels with the animation.
        /// </summary>
        public void ReceiveRootMotionDelta(Vector3 deltaPosition, Quaternion deltaRotation, float rootMotionWeight)
        {
            pendingRootMotionDelta += deltaPosition;
            // Accumulate raw deltas; MoveHybrid applies the weight once (it was previously applied twice).
            pendingRootMotionRotation = deltaRotation * pendingRootMotionRotation;
            pendingRootMotionWeight = Mathf.Max(pendingRootMotionWeight, Mathf.Clamp01(rootMotionWeight));
        }

        /// <summary>
        /// Moves the capsule using a hybrid blend of code-driven <paramref name="desiredDisplacement"/>
        /// and any queued Animator root motion delta. Returns the final actual world displacement.
        /// </summary>
        public Vector3 MoveHybrid(Vector3 desiredDisplacement, float deltaTime, bool allowGroundSnap = true)
        {
            Vector3 blendedDelta = Vector3.Lerp(desiredDisplacement, pendingRootMotionDelta, pendingRootMotionWeight);

            if (pendingRootMotionWeight > 0.001f)
            {
                transform.rotation = transform.rotation * Quaternion.Slerp(Quaternion.identity, pendingRootMotionRotation, pendingRootMotionWeight);
            }

            // Reset root motion accumulator after consuming it.
            pendingRootMotionDelta = Vector3.zero;
            pendingRootMotionRotation = Quaternion.identity;
            pendingRootMotionWeight = 0f;

            Vector3 startPos = transform.position;
            Vector3 movedDelta = CollideAndSlide(blendedDelta);
            transform.position = startPos + movedDelta;

            ProbeGround(allowGroundSnap);

            if (deltaTime > 1e-5f)
            {
                CurrentVelocity = movedDelta / deltaTime;
            }

            return movedDelta;
        }

        /// <summary>
        /// Smoothly resizes the capsule height toward <paramref name="targetHeight"/> while respecting ceiling clearance.
        /// </summary>
        public void UpdateHeight(float targetHeight, float deltaTime)
        {
            if (targetHeight > CurrentHeight + 0.01f && !HasHeadroom(targetHeight))
            {
                return;
            }

            CurrentHeight = Mathf.MoveTowards(CurrentHeight, Mathf.Max(radius * 2f + 0.05f, targetHeight), heightLerpSpeed * deltaTime);
            ApplyCapsuleHeight(CurrentHeight);
        }

        /// <summary>
        /// Checks whether there is enough unobstructed vertical space to expand to <paramref name="targetHeight"/>.
        /// </summary>
        public bool HasHeadroom(float targetHeight)
        {
            float castDistance = Mathf.Max(0f, targetHeight - CurrentHeight);
            if (castDistance <= 0.001f) return true;

            GetCapsulePoints(transform.position, CurrentHeight, out Vector3 bottom, out Vector3 top);
            return !Physics.CapsuleCast(
                bottom,
                top,
                Mathf.Max(0.05f, radius - skinWidth),
                Vector3.up,
                castDistance + skinWidth,
                collisionMask,
                QueryTriggerInteraction.Ignore);
        }

        /// <summary>
        /// Probes left and right sides for a valid vertical wall suitable for wall-running.
        /// </summary>
        public bool ProbeSideWall(
            Vector3 rightDirection,
            float probeDistance,
            out RaycastHit wallHit,
            out int wallSide,
            out CadenceSurface surface)
        {
            Vector3 origin = transform.position + Vector3.up * (CurrentHeight * 0.55f);

            if (CheckWallRay(origin, rightDirection, probeDistance, out wallHit, out surface))
            {
                wallSide = 1;
                return true;
            }
            if (CheckWallRay(origin, -rightDirection, probeDistance, out wallHit, out surface))
            {
                wallSide = -1;
                return true;
            }

            wallHit = default;
            wallSide = 0;
            surface = null;
            return false;
        }

        /// <summary>
        /// Probes straight ahead for a climbable or vaultable wall surface.
        /// </summary>
        public bool ProbeForwardWall(
            Vector3 forwardDirection,
            float probeDistance,
            float heightRatio,
            out RaycastHit hit,
            out CadenceSurface surface)
        {
            Vector3 origin = transform.position + Vector3.up * (CurrentHeight * Mathf.Clamp01(heightRatio));
            return CheckWallRay(origin, forwardDirection, probeDistance, out hit, out surface);
        }

        private bool CheckWallRay(
            Vector3 origin,
            Vector3 direction,
            float distance,
            out RaycastHit hit,
            out CadenceSurface surface)
        {
            if (Physics.Raycast(origin, direction, out hit, distance, collisionMask, QueryTriggerInteraction.Ignore))
            {
                // Ignore floors and ceilings — walls must be reasonably vertical.
                if (Mathf.Abs(hit.normal.y) < 0.35f)
                {
                    surface = CadenceSurface.FindOnCollider(hit.collider);
                    return true;
                }
            }

            surface = null;
            return false;
        }

        private void ProbeGround(bool allowGroundSnap)
        {
            float castDist = allowGroundSnap ? groundSnapDistance : 0.08f;
            GetCapsulePoints(transform.position, CurrentHeight, out Vector3 bottom, out Vector3 top);

            if (Physics.SphereCast(
                bottom + Vector3.up * skinWidth,
                Mathf.Max(0.05f, radius - skinWidth),
                Vector3.down,
                out RaycastHit hit,
                castDist + skinWidth,
                collisionMask,
                QueryTriggerInteraction.Ignore))
            {
                float slopeAngle = Vector3.Angle(hit.normal, Vector3.up);
                IsGrounded = slopeAngle <= maxSlopeAngle;
                GroundNormal = hit.normal;
                GroundSurface = CadenceSurface.FindOnCollider(hit.collider);

                if (allowGroundSnap && IsGrounded && hit.distance > skinWidth)
                {
                    float snap = hit.distance - skinWidth;
                    if (snap > 0f && snap <= groundSnapDistance)
                    {
                        transform.position += Vector3.down * snap;
                    }
                }
                return;
            }

            IsGrounded = false;
            GroundNormal = Vector3.up;
            GroundSurface = null;
        }

        private Vector3 CollideAndSlide(Vector3 displacement)
        {
            Vector3 remaining = displacement;
            Vector3 totalMove = Vector3.zero;
            Vector3 currentPos = transform.position;
            float castRadius = Mathf.Max(0.05f, radius - skinWidth);

            for (int bounce = 0; bounce < maxSlideBounces; bounce++)
            {
                float dist = remaining.magnitude;
                if (dist <= 1e-5f)
                {
                    break;
                }

                Vector3 dir = remaining / dist;
                GetCapsulePoints(currentPos, CurrentHeight, out Vector3 bottom, out Vector3 top);

                if (Physics.CapsuleCast(
                    bottom,
                    top,
                    castRadius,
                    dir,
                    out RaycastHit hit,
                    dist + skinWidth,
                    collisionMask,
                    QueryTriggerInteraction.Ignore))
                {
                    float safeDist = Mathf.Max(0f, hit.distance - skinWidth);
                    Vector3 step = dir * safeDist;
                    currentPos += step;
                    totalMove += step;

                    Vector3 leftover = remaining - step;
                    remaining = Vector3.ProjectOnPlane(leftover, hit.normal);
                }
                else
                {
                    totalMove += remaining;
                    break;
                }
            }

            return totalMove;
        }

        private void GetCapsulePoints(Vector3 worldPos, float height, out Vector3 bottom, out Vector3 top)
        {
            float halfCyl = Mathf.Max(0f, height * 0.5f - radius);
            Vector3 center = worldPos + Vector3.up * (height * 0.5f);
            bottom = center + Vector3.down * halfCyl;
            top = center + Vector3.up * halfCyl;
        }

        private void ApplyCapsuleHeight(float height)
        {
            if (Capsule == null) return;
            Capsule.height = height;
            Capsule.radius = radius;
            Capsule.center = new Vector3(0f, height * 0.5f, 0f);
        }
    }
}
