using UnityEngine;

namespace Cadence
{
    /// <summary>
    /// Motion-matching-ready locomotion interface exposing velocity, facing, desired direction,
    /// and current traversal state so future pose-matching modules (e.g., MxM or custom matchers)
    /// can plug straight into <see cref="CadenceCharacterController"/>.
    /// </summary>
    public interface ICadenceLocomotionSource
    {
        Vector3 WorldVelocity { get; }
        Vector3 DesiredMoveDirection { get; }
        Vector3 FacingDirection { get; }
        CadenceMoveState MoveState { get; }
        bool IsGrounded { get; }
    }

    /// <summary>
    /// High-level hybrid kinematic character controller pairing <see cref="CadenceKinematicMotor"/>,
    /// <see cref="CadenceAnimator"/>, <see cref="CadenceFootIK"/>, and <see cref="CadenceInputReader"/>.
    /// Handles grounded locomotion, slides (zero snap-back!), crouching/crawling with headroom checks,
    /// wall-running (with plane projection &amp; anti-flicker hysteresis), climbing, and vaulting.
    /// </summary>
    [RequireComponent(typeof(CadenceKinematicMotor))]
    [RequireComponent(typeof(CadenceAnimator))]
    [RequireComponent(typeof(CadenceInputReader))]
    [AddComponentMenu("Cadence/Cadence Character Controller")]
    public class CadenceCharacterController : MonoBehaviour, ICadenceLocomotionSource
    {
        [Header("References")]
        [Tooltip("Optional camera Transform for camera-relative movement. Defaults to Camera.main.")]
        public Transform cameraTransform;

        [Header("Locomotion Speeds")]
        [Range(1f, 15f)] public float walkSpeed = 4.5f;
        [Range(2f, 20f)] public float sprintSpeed = 7.5f;
        [Range(1f, 8f)] public float crouchSpeed = 2.6f;
        [Range(5f, 40f)] public float groundAcceleration = 18f;
        [Range(1f, 20f)] public float airControl = 6f;
        [Range(2f, 25f)] public float rotationSpeed = 12f;

        [Header("Jumping & Gravity")]
        [Range(1f, 20f)] public float jumpForce = 7.2f;
        [Range(-40f, -2f)] public float gravity = -20f;
        [Range(0f, 0.3f)] public float coyoteTime = 0.12f;
        [Tooltip("Buffer window so pressing Jump slightly before landing still executes on touchdown.")]
        [Range(0f, 0.3f)] public float jumpBufferTime = 0.12f;

        [Header("Slide")]
        [Tooltip("Code-driven slide burst speed (used when Slide clip rootMotionWeight < 1).")]
        [Range(2f, 20f)] public float slideSpeed = 9.5f;
        [Range(0.2f, 2.0f)] public float slideDuration = 0.75f;

        [Header("Wall Running")]
        [Tooltip("Minimum horizontal speed required to attach to a WallRunnable surface.")]
        [Range(1f, 15f)] public float wallRunMinSpeed = 3.5f;
        [Range(2f, 20f)] public float wallRunSpeed = 8.0f;
        [Tooltip("Reduced gravity applied while running along a wall.")]
        [Range(-10f, 0f)] public float wallRunGravity = -2.0f;
        [Range(0.4f, 1.5f)] public float wallProbeDistance = 0.75f;
        [Tooltip("Cooldown after jumping off a wall so the character doesn't re-stick immediately.")]
        [Range(0.05f, 1.0f)] public float wallRunReattachCooldown = 0.32f;
        [Tooltip("Force pushing outward from the wall when jumping off.")]
        [Range(1f, 15f)] public float wallJumpOutForce = 6.5f;

        [Header("Climbing")]
        [Range(1f, 10f)] public float climbSpeed = 3.2f;
        [Range(0.4f, 1.5f)] public float climbProbeDistance = 0.75f;
        [Tooltip("Cooldown after detaching from a climb so holding Climb doesn't re-attach on the next frame.")]
        [Range(0.05f, 1.0f)] public float climbReattachCooldown = 0.3f;

        [Header("Vaulting")]
        [Tooltip("Automatically vault over Vaultable obstacles when pressing Jump near them.")]
        public bool enableVaulting = true;
        [Range(0.4f, 2.0f)] public float vaultProbeDistance = 1.0f;
        [Range(0.2f, 1.2f)] public float vaultDuration = 0.42f;
        [Range(0.5f, 3.0f)] public float vaultForwardDistance = 1.35f;
        [Range(0.05f, 1.0f)] public float vaultCooldown = 0.35f;

        [Header("Lean & Tilt Signals")]
        [Tooltip("Target visual/camera roll angle (degrees) while wall-running.")]
        [Range(0f, 30f)] public float wallRunLeanDegrees = 12f;
        [Tooltip("Target visual pitch/tilt angle (degrees) while sliding.")]
        [Range(0f, 30f)] public float slideTiltDegrees = 8f;
        [Range(2f, 25f)] public float leanBlendSpeed = 10f;

        [Header("Target Sensor (Enemies / Interactables)")]
        [Range(1f, 15f)] public float targetScanRadius = 5f;
        [Range(15f, 180f)] public float targetScanConeAngle = 75f;
        public LayerMask targetLayerMask = ~0;

        [Header("Animation Clips (Optional Drag-and-Drop)")]
        public CadenceClipConfig idleClip = new CadenceClipConfig { loop = true, priority = CadencePriority.Idle };
        public CadenceClipConfig walkClip = new CadenceClipConfig { loop = true, priority = CadencePriority.Locomotion };
        public CadenceClipConfig sprintClip = new CadenceClipConfig { loop = true, priority = CadencePriority.Locomotion };
        public CadenceClipConfig jumpClip = new CadenceClipConfig { loop = false, priority = CadencePriority.Traversal };
        public CadenceClipConfig slideClip = new CadenceClipConfig { loop = false, priority = CadencePriority.Traversal, rootMotionWeight = 1f };
        public CadenceClipConfig vaultClip = new CadenceClipConfig { loop = false, priority = CadencePriority.Traversal, rootMotionWeight = 1f };
        public CadenceClipConfig crouchClip = new CadenceClipConfig { loop = true, priority = CadencePriority.Locomotion };
        public CadenceClipConfig wallRunLeftClip = new CadenceClipConfig { loop = true, priority = CadencePriority.Traversal };
        public CadenceClipConfig wallRunRightClip = new CadenceClipConfig { loop = true, priority = CadencePriority.Traversal };
        [Tooltip("Optional headfirst wall-run entry clip played when approaching a WallRunnable wall straight on.")]
        public CadenceClipConfig wallRunEntryClip = new CadenceClipConfig { loop = false, priority = CadencePriority.Traversal };
        public CadenceClipConfig climbClip = new CadenceClipConfig { loop = true, priority = CadencePriority.Traversal };
        [Tooltip("Optional. Falls back to crouchClip while crawling under low ceilings.")]
        public CadenceClipConfig crawlClip = new CadenceClipConfig { loop = true, priority = CadencePriority.Locomotion };
        [Tooltip("Optional. Played while airborne once higher-priority clips (jump) have finished.")]
        public CadenceClipConfig fallClip = new CadenceClipConfig { loop = true, priority = CadencePriority.Locomotion };
        [Tooltip("Optional. Played briefly upon touching down after a fall.")]
        public CadenceClipConfig landClip = new CadenceClipConfig { loop = false, priority = CadencePriority.Traversal };
        [Tooltip("Optional. Played when landing hard while moving forward.")]
        public CadenceClipConfig rollClip = new CadenceClipConfig { loop = false, priority = CadencePriority.Traversal, rootMotionWeight = 1f };
        [Tooltip("Optional. Played when kicking off a wall-run.")]
        public CadenceClipConfig wallJumpOffClip = new CadenceClipConfig { loop = false, priority = CadencePriority.Traversal };

        public CadenceMoveState MoveState { get; private set; } = CadenceMoveState.Grounded;
        public Vector3 WorldVelocity => motor != null ? motor.CurrentVelocity : Vector3.zero;
        public Vector3 DesiredMoveDirection { get; private set; }
        public Vector3 FacingDirection => transform.forward;
        public bool IsGrounded => motor != null && motor.IsGrounded;
        public Vector3 ActiveWallNormal => activeWallNormal;
        public int ActiveWallSide => activeWallSide;

        /// <summary>Smoothed camera/body roll angle in degrees (negative = left wall, positive = right wall).</summary>
        public float WallLeanAngle { get; private set; }

        /// <summary>Smoothed forward/back tilt angle in degrees while sliding.</summary>
        public float SlideTilt { get; private set; }

        /// <summary>Best <see cref="CadenceTarget"/> currently inside the forward sensor cone.</summary>
        public CadenceTarget CurrentTarget { get; private set; }
        public float TargetDistance { get; private set; }
        public Vector3 TargetDirection { get; private set; }

        private CadenceKinematicMotor motor;
        private CadenceAnimator cadenceAnim;
        private CadenceInputReader input;
        private CadenceFootIK footIK;
        private CadenceWallSensor wallSensor;

        private Vector3 planarVelocity;
        private float verticalVelocity;
        private float lastGroundedTime = -10f;
        private float lastJumpPressedTime = -10f;
        private bool wasGroundedLastFrame = true;
        private float slideTimer;
        private float wallCooldownTimer;
        private Collider lastWallCollider;
        private float climbCooldownTimer;
        private float vaultCooldownTimer;
        private float vaultTimer;
        private Vector3 vaultStartPos;
        private Vector3 vaultEndPos;
        private Vector3 activeWallNormal;
        private int activeWallSide;
        private CadenceSurface activeWallSurface;
        private readonly Collider[] targetOverlapBuffer = new Collider[16];

        private void Awake()
        {
            motor = GetComponent<CadenceKinematicMotor>();
            cadenceAnim = GetComponent<CadenceAnimator>();
            input = GetComponent<CadenceInputReader>();
            footIK = GetComponent<CadenceFootIK>();
            wallSensor = GetComponent<CadenceWallSensor>();
            cadenceAnim.SetRootMotionReceiver(motor);

            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (wallCooldownTimer > 0f) wallCooldownTimer -= dt;
            if (climbCooldownTimer > 0f) climbCooldownTimer -= dt;
            if (vaultCooldownTimer > 0f) vaultCooldownTimer -= dt;
            // Only refresh coyote time while not rising, so the ground probe still reading "grounded"
            // for a few frames after take-off (high frame rates) can't grant a second jump.
            if (motor.IsGrounded && verticalVelocity <= 0.01f) lastGroundedTime = Time.time;

            DesiredMoveDirection = ComputeDesiredMoveDirection(input.MoveInput);
            ScanForTarget();

            bool jumpPressed = input.ConsumeJumpPressed();
            if (jumpPressed) lastJumpPressedTime = Time.time;
            bool bufferedJump = (Time.time - lastJumpPressedTime) <= jumpBufferTime;
            bool crouchPressed = input.ConsumeCrouchPressed();

            switch (MoveState)
            {
                case CadenceMoveState.Vaulting:
                    UpdateVaulting(dt);
                    break;

                case CadenceMoveState.WallRunning:
                    UpdateWallRun(dt, jumpPressed);
                    break;

                case CadenceMoveState.Climbing:
                    UpdateClimbing(dt, jumpPressed);
                    break;

                case CadenceMoveState.Sliding:
                    UpdateSliding(dt, jumpPressed);
                    break;

                default:
                    UpdateStandardMovement(dt, bufferedJump, crouchPressed);
                    break;
            }

            if (!wasGroundedLastFrame && motor.IsGrounded)
            {
                lastWallCollider = null;
                if (MoveState == CadenceMoveState.Grounded)
                {
                    if (input.MoveInput.sqrMagnitude > 0.2f && rollClip.IsValid)
                        cadenceAnim.Play(rollClip, 0, null, true);
                    else if (landClip.IsValid)
                        cadenceAnim.Play(landClip, 0, null, true);
                }
            }
            wasGroundedLastFrame = motor.IsGrounded;

            UpdateLeanSignals(dt);
            UpdateFootIK();
            UpdateAnimations();
        }

        private void UpdateStandardMovement(float dt, bool jumpPressed, bool crouchPressed)
        {
            bool wantsCrouch = input.CrouchHeld || !motor.HasHeadroom(motor.standingHeight);

            // Start a slide when tapping crouch while sprinting on the ground.
            if (crouchPressed && motor.IsGrounded && input.SprintHeld && planarVelocity.magnitude > walkSpeed * 0.85f)
            {
                bool canSlide = motor.GroundSurface == null || motor.GroundSurface.IsSlideSurface;
                if (canSlide)
                {
                    EnterSlide();
                    return;
                }
            }

            // Try vaulting over a low Vaultable obstacle when pressing Jump near it.
            if (enableVaulting && jumpPressed && vaultCooldownTimer <= 0f && TryStartVault())
            {
                return;
            }

            // Try attaching to a Climbable wall straight ahead.
            if (input.ClimbHeld && climbCooldownTimer <= 0f && motor.ProbeForwardWall(transform.forward, climbProbeDistance, 0.6f, out RaycastHit climbHit, out CadenceSurface climbSurf))
            {
                if (climbSurf != null && climbSurf.IsClimbable)
                {
                    MoveState = CadenceMoveState.Climbing;
                    activeWallNormal = climbHit.normal;
                    activeWallSurface = climbSurf;
                    verticalVelocity = 0f;
                    planarVelocity = Vector3.zero;
                    return;
                }
            }

            // Try attaching to a WallRunnable wall when airborne & moving fast enough.
            // Uses CadenceWallSensor (if present) to distinguish headfirst entry vs. side attach,
            // and per-wall cooldown so you can immediately ping-pong L -> R -> L -> R across corridors!
            if (!motor.IsGrounded && planarVelocity.magnitude >= wallRunMinSpeed)
            {
                if (wallSensor != null && wallSensor.HasHeadOnWall && wallSensor.ForwardSurface != null && wallSensor.ForwardSurface.IsWallRunnable)
                {
                    bool blockedHeadOn = wallSensor.ForwardHit.collider == lastWallCollider && wallCooldownTimer > 0f;
                    if (!blockedHeadOn)
                    {
                        MoveState = CadenceMoveState.WallRunning;
                        activeWallNormal = wallSensor.ForwardHit.normal;
                        activeWallSide = input.MoveInput.x < -0.1f ? -1 : 1;
                        activeWallSurface = wallSensor.ForwardSurface;
                        lastWallCollider = wallSensor.ForwardHit.collider;
                        verticalVelocity = Mathf.Max(verticalVelocity, 2.2f);
                        if (wallRunEntryClip.IsValid) cadenceAnim.Play(wallRunEntryClip, 0, null, true);
                        return;
                    }
                }

                if (motor.ProbeSideWall(transform.right, wallProbeDistance, out RaycastHit wallHit, out int side, out CadenceSurface wallSurf))
                {
                    bool blockedBySameWall = wallHit.collider == lastWallCollider && wallCooldownTimer > 0f;
                    if (!blockedBySameWall && wallSurf != null && wallSurf.IsWallRunnable)
                    {
                        MoveState = CadenceMoveState.WallRunning;
                        activeWallNormal = wallHit.normal;
                        activeWallSide = side;
                        activeWallSurface = wallSurf;
                        lastWallCollider = wallHit.collider;
                        verticalVelocity = Mathf.Max(verticalVelocity, 0f);
                        return;
                    }
                }
            }

            // Standard velocity acceleration.
            float targetSpeed = wantsCrouch ? crouchSpeed : (input.SprintHeld ? sprintSpeed : walkSpeed);
            Vector3 targetVel = DesiredMoveDirection * targetSpeed;
            float accel = motor.IsGrounded ? groundAcceleration : airControl;
            planarVelocity = Vector3.MoveTowards(planarVelocity, targetVel, accel * dt);

            // Smoothly face movement direction.
            if (DesiredMoveDirection.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(DesiredMoveDirection, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * dt);
            }

            // Gravity & Coyote-time + buffered jump.
            bool canJump = (Time.time - lastGroundedTime) <= coyoteTime;
            if (jumpPressed && canJump && motor.HasHeadroom(motor.standingHeight))
            {
                verticalVelocity = jumpForce;
                lastGroundedTime = -10f;
                lastJumpPressedTime = -10f;
                cadenceAnim.Play(jumpClip, 0, null, true);
            }
            else if (motor.IsGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }
            else
            {
                verticalVelocity += gravity * dt;
            }

            // Capsule height override from active clip or crouch state.
            var clipOverride = cadenceAnim.CurrentCapsuleOverride;
            float targetHeight = clipOverride.overrideHeight
                ? clipOverride.targetHeight
                : (wantsCrouch ? motor.crouchHeight : motor.standingHeight);
            motor.UpdateHeight(targetHeight, dt);

            Vector3 desiredDisp = (planarVelocity + Vector3.up * verticalVelocity) * dt;
            motor.MoveHybrid(desiredDisp, dt, allowGroundSnap: verticalVelocity <= 0f);

            if (!motor.IsGrounded)
            {
                MoveState = CadenceMoveState.Airborne;
            }
            else if (wantsCrouch)
            {
                // Crawling = crouched under geometry that blocks standing up.
                MoveState = motor.HasHeadroom(motor.standingHeight) ? CadenceMoveState.Crouching : CadenceMoveState.Crawling;
            }
            else
            {
                MoveState = CadenceMoveState.Grounded;
            }
        }

        private void EnterSlide()
        {
            MoveState = CadenceMoveState.Sliding;
            slideTimer = slideDuration;
            float mult = motor.GroundSurface != null ? motor.GroundSurface.SlideSpeedMultiplier : 1f;
            Vector3 dir = DesiredMoveDirection.sqrMagnitude > 0.01f ? DesiredMoveDirection : transform.forward;
            planarVelocity = dir * (slideSpeed * mult);

            cadenceAnim.Play(slideClip, 0, () =>
            {
                if (MoveState == CadenceMoveState.Sliding)
                {
                    ExitSlide();
                }
            }, true);
        }

        private void UpdateSliding(float dt, bool jumpPressed)
        {
            slideTimer -= dt;
            motor.UpdateHeight(motor.slideHeight, dt);

            if (jumpPressed && motor.HasHeadroom(motor.standingHeight))
            {
                ExitSlide();
                verticalVelocity = jumpForce;
                cadenceAnim.Play(jumpClip, 0, null, true);
                return;
            }

            float friction = motor.GroundSurface != null ? motor.GroundSurface.FrictionMultiplier : 1f;
            planarVelocity = Vector3.MoveTowards(planarVelocity, Vector3.zero, (4f * friction) * dt);
            verticalVelocity = motor.IsGrounded ? -2f : verticalVelocity + gravity * dt;

            // Both code velocity AND Slide clip root motion are swept directly through the capsule — ZERO snap-back!
            motor.MoveHybrid((planarVelocity + Vector3.up * verticalVelocity) * dt, dt, allowGroundSnap: true);

            if (slideTimer <= 0f && !slideClip.IsValid)
            {
                ExitSlide();
            }
            else if (slideTimer <= 0f && cadenceAnim.Layers.Count > 0 && cadenceAnim.Layers[0].ActivePriority < CadencePriority.Traversal)
            {
                ExitSlide();
            }
        }

        private void ExitSlide()
        {
            cadenceAnim.ReleaseLayerPriority(0);
            MoveState = motor.HasHeadroom(motor.standingHeight)
                ? (motor.IsGrounded ? CadenceMoveState.Grounded : CadenceMoveState.Airborne)
                : CadenceMoveState.Crouching;
        }

        private void UpdateWallRun(float dt, bool jumpPressed)
        {
            // Keep verifying the wall exists & is still WallRunnable so we never flicker or float off edges.
            if (!motor.ProbeSideWall(transform.right, wallProbeDistance + 0.15f, out RaycastHit wallHit, out int side, out CadenceSurface surf)
                || surf == null || !surf.IsWallRunnable
                || motor.IsGrounded)
            {
                ExitWallRun();
                return;
            }

            activeWallNormal = wallHit.normal;
            activeWallSide = side;
            activeWallSurface = surf;

            // Project forward movement strictly onto the wall plane so we never scrape or bounce!
            Vector3 wallForward = Vector3.Cross(activeWallNormal, Vector3.up);
            if (Vector3.Dot(wallForward, transform.forward) < 0f)
            {
                wallForward = -wallForward;
            }

            float speed = wallRunSpeed * surf.WallRunSpeedMultiplier;
            planarVelocity = wallForward.normalized * speed;
            verticalVelocity += wallRunGravity * dt;

            if (jumpPressed)
            {
                ExitWallRun();
                verticalVelocity = jumpForce;
                planarVelocity += activeWallNormal * wallJumpOutForce;
                lastJumpPressedTime = -10f;
                cadenceAnim.Play(wallJumpOffClip.IsValid ? wallJumpOffClip : jumpClip, 0, null, true);
                return;
            }

            Quaternion targetRot = Quaternion.LookRotation(wallForward.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * dt);

            // Slight gentle bias toward the wall plane keeps the capsule firmly attached without jitter.
            Vector3 stickBias = -activeWallNormal * 1.5f;
            motor.MoveHybrid((planarVelocity + Vector3.up * verticalVelocity + stickBias) * dt, dt, allowGroundSnap: false);
        }

        private void ExitWallRun()
        {
            wallCooldownTimer = wallRunReattachCooldown;
            activeWallSide = 0;
            activeWallSurface = null;
            cadenceAnim.ReleaseLayerPriority(0);
            MoveState = CadenceMoveState.Airborne;
        }

        private void UpdateClimbing(float dt, bool jumpPressed)
        {
            if (!input.ClimbHeld || jumpPressed)
            {
                climbCooldownTimer = climbReattachCooldown;
                activeWallSurface = null;
                cadenceAnim.ReleaseLayerPriority(0);
                if (jumpPressed)
                {
                    verticalVelocity = jumpForce * 0.85f;
                    planarVelocity = activeWallNormal * (wallJumpOutForce * 0.6f);
                }
                MoveState = CadenceMoveState.Airborne;
                return;
            }

            if (!motor.ProbeForwardWall(-activeWallNormal, climbProbeDistance + 0.15f, 0.5f, out RaycastHit hit, out CadenceSurface surf)
                || surf == null || !surf.IsClimbable)
            {
                // Cleared the top edge — give a gentle hop onto the ledge!
                climbCooldownTimer = climbReattachCooldown;
                activeWallSurface = null;
                verticalVelocity = jumpForce * 0.55f;
                planarVelocity = transform.forward * 2.5f;
                cadenceAnim.ReleaseLayerPriority(0);
                MoveState = CadenceMoveState.Airborne;
                return;
            }

            activeWallNormal = hit.normal;
            float speed = climbSpeed * surf.ClimbSpeedMultiplier;
            Vector3 wallRight = Vector3.Cross(Vector3.up, activeWallNormal).normalized;
            Vector3 climbMove = (Vector3.up * input.MoveInput.y + wallRight * input.MoveInput.x) * speed;

            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(-activeWallNormal, Vector3.up), rotationSpeed * dt);
            motor.MoveHybrid(climbMove * dt, dt, allowGroundSnap: false);
        }

        private bool TryStartVault()
        {
            // Waist ray must hit a Vaultable obstacle, and chest ray must be clear above it.
            if (!motor.ProbeForwardWall(transform.forward, vaultProbeDistance, 0.38f, out RaycastHit waistHit, out CadenceSurface surf)
                || surf == null || !surf.IsVaultable)
            {
                return false;
            }

            Vector3 chestOrigin = transform.position + Vector3.up * (motor.standingHeight * 0.85f);
            if (Physics.Raycast(chestOrigin, transform.forward, vaultProbeDistance + 0.3f, motor.collisionMask, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            MoveState = CadenceMoveState.Vaulting;
            vaultTimer = 0f;
            vaultStartPos = transform.position;
            float obstacleTopY = waistHit.collider.bounds.max.y;
            vaultEndPos = transform.position + (-waistHit.normal).normalized * vaultForwardDistance;
            vaultEndPos.y = Mathf.Max(transform.position.y, obstacleTopY + 0.05f);
            verticalVelocity = 0f;

            cadenceAnim.Play(vaultClip, 0, () =>
            {
                if (MoveState == CadenceMoveState.Vaulting && vaultClip.IsValid && vaultClip.rootMotionWeight > 0.5f)
                {
                    ExitVault();
                }
            }, true);

            return true;
        }

        private void UpdateVaulting(float dt)
        {
            vaultTimer += dt;
            float t = Mathf.Clamp01(vaultTimer / Mathf.Max(0.05f, vaultDuration));

            // If vaultClip supplies root motion, sweep it directly; otherwise drive a smooth procedural arc.
            if (vaultClip.IsValid && vaultClip.rootMotionWeight > 0.5f)
            {
                motor.MoveHybrid(Vector3.zero, dt, allowGroundSnap: false);
            }
            else
            {
                float arcHeight = Mathf.Sin(t * Mathf.PI) * 0.35f;
                Vector3 nextPos = Vector3.Lerp(vaultStartPos, vaultEndPos, t) + Vector3.up * arcHeight;
                motor.MoveHybrid(nextPos - transform.position, dt, allowGroundSnap: false);
            }

            if (t >= 1f)
            {
                ExitVault();
            }
        }

        private void ExitVault()
        {
            vaultCooldownTimer = vaultCooldown;
            cadenceAnim.ReleaseLayerPriority(0);
            MoveState = motor.IsGrounded ? CadenceMoveState.Grounded : CadenceMoveState.Airborne;
        }

        private void UpdateLeanSignals(float dt)
        {
            float targetLean = MoveState == CadenceMoveState.WallRunning
                ? activeWallSide * wallRunLeanDegrees
                : 0f;
            float targetSlide = MoveState == CadenceMoveState.Sliding
                ? slideTiltDegrees
                : 0f;

            WallLeanAngle = Mathf.MoveTowards(WallLeanAngle, targetLean, leanBlendSpeed * 5f * dt);
            SlideTilt = Mathf.MoveTowards(SlideTilt, targetSlide, leanBlendSpeed * 5f * dt);
        }

        private void ScanForTarget()
        {
            int count = Physics.OverlapSphereNonAlloc(
                transform.position + Vector3.up,
                targetScanRadius,
                targetOverlapBuffer,
                targetLayerMask,
                QueryTriggerInteraction.Collide);

            CadenceTarget best = null;
            float bestScore = float.MinValue;
            float bestDist = 0f;
            Vector3 bestDir = Vector3.zero;
            Vector3 forward = transform.forward;
            Vector3 eyePos = transform.position + Vector3.up * (motor.CurrentHeight * 0.7f);

            for (int i = 0; i < count; i++)
            {
                var col = targetOverlapBuffer[i];
                if (col == null) continue;
                var target = col.GetComponentInParent<CadenceTarget>();
                if (target == null || target.gameObject == gameObject) continue;

                Vector3 toTarget = target.FocusPoint - eyePos;
                float dist = toTarget.magnitude;
                float maxDist = target.maxDetectDistance > 0f ? target.maxDetectDistance : targetScanRadius;
                if (dist > maxDist || dist <= 1e-4f) continue;

                Vector3 dir = toTarget / dist;
                float angle = Vector3.Angle(forward, dir);
                if (angle > targetScanConeAngle) continue;

                float score = target.priority * 100f - dist * 2f - angle * 0.25f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = target;
                    bestDist = dist;
                    bestDir = dir;
                }
            }

            CurrentTarget = best;
            TargetDistance = bestDist;
            TargetDirection = bestDir;
        }

        private void UpdateFootIK()
        {
            if (footIK == null) return;

            if (MoveState == CadenceMoveState.WallRunning)
            {
                footIK.SetSurfaceMode(-activeWallNormal, 0.9f);
            }
            else if (MoveState == CadenceMoveState.Grounded || MoveState == CadenceMoveState.Crouching || MoveState == CadenceMoveState.Crawling)
            {
                footIK.SetSurfaceMode(Vector3.down, 1f);
            }
            else
            {
                footIK.SetSurfaceMode(Vector3.down, 0f);
            }
        }

        private void UpdateAnimations()
        {
            switch (MoveState)
            {
                case CadenceMoveState.WallRunning:
                    cadenceAnim.Play(activeWallSide < 0 ? wallRunLeftClip : wallRunRightClip, 0);
                    break;

                case CadenceMoveState.Climbing:
                    cadenceAnim.Play(climbClip, 0);
                    break;

                case CadenceMoveState.Sliding:
                    // Slide clip is already playing with Traversal priority.
                    break;

                case CadenceMoveState.Airborne:
                    cadenceAnim.Play(fallClip, 0);
                    break;

                case CadenceMoveState.Crawling:
                    cadenceAnim.Play(crawlClip.IsValid ? crawlClip : crouchClip, 0);
                    break;

                case CadenceMoveState.Crouching:
                    cadenceAnim.Play(crouchClip, 0);
                    break;

                case CadenceMoveState.Grounded:
                    float speed = planarVelocity.magnitude;
                    if (speed < 0.25f)
                    {
                        cadenceAnim.Play(idleClip, 0);
                    }
                    else if (input.SprintHeld && speed > walkSpeed * 0.9f)
                    {
                        cadenceAnim.Play(sprintClip, 0);
                    }
                    else
                    {
                        cadenceAnim.Play(walkClip, 0);
                    }
                    break;
            }
        }

        private Vector3 ComputeDesiredMoveDirection(Vector2 moveInput)
        {
            if (moveInput.sqrMagnitude <= 1e-4f)
            {
                return Vector3.zero;
            }

            Vector3 forward = cameraTransform != null ? cameraTransform.forward : Vector3.forward;
            Vector3 right = cameraTransform != null ? cameraTransform.right : Vector3.right;
            forward.y = 0f;
            right.y = 0f;
            forward.Normalize();
            right.Normalize();

            return (forward * moveInput.y + right * moveInput.x).normalized;
        }
    }
}
