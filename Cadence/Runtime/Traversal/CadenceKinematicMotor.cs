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

        [Tooltip("Maximum curb/stair height the capsule automatically steps up when grounded.")]
        [Range(0f, 0.6f)]
        public float maxStepHeight = 0.32f;

        [Header("Debug")]
        [Tooltip("Draw ground cast sphere and collision gizmos in the Scene view when selected.")]
        public bool drawDebugGizmos = true;

        public CapsuleCollider Capsule { get; private set; }
        public bool IsGrounded { get; private set; }
        public Vector3 GroundNormal { get; private set; } = Vector3.up;
        public CadenceSurface GroundSurface { get; private set; }
        public float CurrentHeight { get; private set; }
        public Vector3 CurrentVelocity { get; private set; }

        private Vector3 pendingRootMotionDelta;
        private Quaternion pendingRootMotionRotation = Quaternion.identity;
        private float pendingRootMotionWeight;
        private readonly Collider[] overlapBuffer = new Collider[16];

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
            // Depenetrate BEFORE casting so a 1 mm overlap can never cause CapsuleCast/SphereCast to ignore the floor.
            Depenetrate();
            Vector3 posAfterPreDepen = transform.position;
            Vector3 movedDelta = CollideAndSlide(blendedDelta);
            transform.position = posAfterPreDepen + movedDelta;
            // Depenetrate AFTER sliding to prevent sinking into dynamic or angled geometry.
            Depenetrate();

            ProbeGround(allowGroundSnap);

            if (deltaTime > 1e-5f)
            {
                CurrentVelocity = (transform.position - startPos) / deltaTime;
            }

            return transform.position - startPos;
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
            RaycastHit[] hits = Physics.CapsuleCastAll(
                bottom,
                top,
                Mathf.Max(0.05f, radius - skinWidth),
                Vector3.up,
                castDistance + skinWidth,
                collisionMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hits.Length; i++)
            {
                if (!IsSelfCollider(hits[i].collider)) return false;
            }
            return true;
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
            RaycastHit[] hits = Physics.RaycastAll(origin, direction, distance, collisionMask, QueryTriggerInteraction.Ignore);
            float closestDist = float.MaxValue;
            bool found = false;
            hit = default;
            surface = null;

            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (IsSelfCollider(h.collider)) continue;
                // Ignore floors and ceilings — walls must be reasonably vertical.
                if (Mathf.Abs(h.normal.y) >= 0.35f) continue;

                if (h.distance < closestDist)
                {
                    closestDist = h.distance;
                    hit = h;
                    surface = CadenceSurface.FindOnCollider(h.collider);
                    found = true;
                }
            }

            return found;
        }

        private void ProbeGround(bool allowGroundSnap)
        {
            float castDist = allowGroundSnap ? groundSnapDistance : 0.08f;
            GetCapsulePoints(transform.position, CurrentHeight, out Vector3 bottom, out Vector3 top);

            RaycastHit[] hits = Physics.SphereCastAll(
                bottom + Vector3.up * skinWidth,
                Mathf.Max(0.05f, radius - skinWidth),
                Vector3.down,
                castDist + skinWidth,
                collisionMask,
                QueryTriggerInteraction.Ignore);

            float closestDist = float.MaxValue;
            bool found = false;
            RaycastHit bestHit = default;

            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (IsSelfCollider(h.collider)) continue;
                if (h.distance < closestDist)
                {
                    closestDist = h.distance;
                    bestHit = h;
                    found = true;
                }
            }

            if (found)
            {
                float slopeAngle = Vector3.Angle(bestHit.normal, Vector3.up);
                IsGrounded = slopeAngle <= maxSlopeAngle;
                GroundNormal = bestHit.normal;
                GroundSurface = CadenceSurface.FindOnCollider(bestHit.collider);

                if (allowGroundSnap && IsGrounded && bestHit.distance > skinWidth)
                {
                    float snap = bestHit.distance - skinWidth;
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

                if (CastCapsuleClosest(bottom, top, castRadius, dir, dist + skinWidth, out RaycastHit hit))
                {
                    // Attempt stair/curb step-up when hitting a near-vertical step while grounded.
                    if (IsGrounded && maxStepHeight > 0.01f && Mathf.Abs(hit.normal.y) < 0.3f)
                    {
                        Vector3 planarLeftover = new Vector3(remaining.x, 0f, remaining.z);
                        if (planarLeftover.sqrMagnitude > 1e-6f && TryStepUp(ref currentPos, ref totalMove, planarLeftover, castRadius))
                        {
                            remaining = new Vector3(0f, remaining.y, 0f);
                            continue;
                        }
                    }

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

        private bool TryStepUp(ref Vector3 currentPos, ref Vector3 totalMove, Vector3 planarMove, float castRadius)
        {
            Vector3 liftedPos = currentPos + Vector3.up * maxStepHeight;
            GetCapsulePoints(currentPos, CurrentHeight, out Vector3 b0, out Vector3 t0);
            if (CastCapsuleClosest(b0, t0, castRadius, Vector3.up, maxStepHeight, out _))
            {
                return false;
            }

            float planarDist = planarMove.magnitude;
            Vector3 planarDir = planarMove / planarDist;
            GetCapsulePoints(liftedPos, CurrentHeight, out Vector3 b1, out Vector3 t1);
            if (CastCapsuleClosest(b1, t1, castRadius, planarDir, planarDist + skinWidth, out _))
            {
                return false;
            }

            Vector3 forwardPos = liftedPos + planarMove;
            GetCapsulePoints(forwardPos, CurrentHeight, out Vector3 b2, out Vector3 t2);
            if (CastCapsuleClosest(b2, t2, castRadius, Vector3.down, maxStepHeight + skinWidth, out RaycastHit downHit))
            {
                float drop = Mathf.Max(0f, downHit.distance - skinWidth);
                Vector3 landedPos = forwardPos + Vector3.down * drop;
                if (landedPos.y > currentPos.y + 0.005f)
                {
                    totalMove += landedPos - currentPos;
                    currentPos = landedPos;
                    return true;
                }
            }

            return false;
        }

        private bool CastCapsuleClosest(
            Vector3 bottom,
            Vector3 top,
            float castRadius,
            Vector3 dir,
            float distance,
            out RaycastHit closestHit)
        {
            RaycastHit[] hits = Physics.CapsuleCastAll(bottom, top, castRadius, dir, distance, collisionMask, QueryTriggerInteraction.Ignore);
            float closestDist = float.MaxValue;
            closestHit = default;
            bool found = false;

            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (IsSelfCollider(h.collider)) continue;
                if (h.distance < closestDist)
                {
                    closestDist = h.distance;
                    closestHit = h;
                    found = true;
                }
            }

            return found;
        }

        /// <summary>
        /// Resolves overlapping colliders using non-allocating <see cref="Physics.OverlapCapsuleNonAlloc"/>
        /// and <see cref="Physics.ComputePenetration"/> so micro-overlaps can never break cast grounding.
        /// </summary>
        private void Depenetrate()
        {
            if (Capsule == null) return;
            GetCapsulePoints(transform.position, CurrentHeight, out Vector3 bottom, out Vector3 top);
            int count = Physics.OverlapCapsuleNonAlloc(
                bottom,
                top,
                radius,
                overlapBuffer,
                collisionMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                Collider other = overlapBuffer[i];
                if (other == null || IsSelfCollider(other)) continue;

                if (Physics.ComputePenetration(
                    Capsule, transform.position, transform.rotation,
                    other, other.transform.position, other.transform.rotation,
                    out Vector3 sepDir, out float sepDist))
                {
                    if (sepDist > 0f)
                    {
                        transform.position += sepDir * (sepDist + 0.001f);
                    }
                }
            }
        }

        private bool IsSelfCollider(Collider col)
        {
            if (col == null) return true;
            return col.transform == transform || col.transform.IsChildOf(transform);
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawDebugGizmos) return;
            float h = Application.isPlaying ? CurrentHeight : standingHeight;
            GetCapsulePoints(transform.position, h, out Vector3 bottom, out Vector3 top);
            Gizmos.color = IsGrounded ? new Color(0.2f, 0.95f, 0.4f, 0.7f) : new Color(1f, 0.6f, 0.2f, 0.7f);
            Gizmos.DrawWireSphere(bottom, radius);
            Gizmos.DrawWireSphere(top, radius);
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
