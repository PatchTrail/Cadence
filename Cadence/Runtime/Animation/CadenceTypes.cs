using UnityEngine;

namespace Cadence
{
    /// <summary>
    /// Action priority levels used to prevent low-priority animations from interrupting active actions.
    /// Higher integer value wins unless <c>forceInterrupt</c> is passed.
    /// </summary>
    public enum CadencePriority
    {
        Idle = 0,
        Locomotion = 10,
        Traversal = 25,
        Action = 40,
        Dodge = 55,
        Hitstun = 75,
        Override = 100
    }

    /// <summary>
    /// High-level movement state reported by <see cref="CadenceCharacterController"/>.
    /// </summary>
    public enum CadenceMoveState
    {
        Grounded = 0,
        Airborne = 1,
        Sliding = 2,
        Crouching = 3,
        Crawling = 4,
        WallRunning = 5,
        Climbing = 6,
        Vaulting = 7
    }

    /// <summary>
    /// Receiver implemented by kinematic motors so <see cref="CadenceAnimator"/> can forward
    /// root motion deltas directly through capsule collision sweeps with zero snap-back.
    /// </summary>
    public interface ICadenceRootMotionReceiver
    {
        void ReceiveRootMotionDelta(Vector3 deltaPosition, Quaternion deltaRotation, float rootMotionWeight);
    }

    /// <summary>
    /// Normalized time window event fired during a clip (inspired by Unreal AnimNotifyState).
    /// </summary>
    [System.Serializable]
    public struct CadenceNotifyWindow
    {
        [Tooltip("Name/tag passed to listeners (e.g., 'Hitbox', 'Invulnerable', 'SlideBoost', 'VaultExit').")]
        public string tag;

        [Tooltip("Normalized clip time [0..1] when this window begins.")]
        [Range(0f, 1f)]
        public float startNormalizedTime;

        [Tooltip("Normalized clip time [0..1] when this window ends.")]
        [Range(0f, 1f)]
        public float endNormalizedTime;
    }

    /// <summary>
    /// Optional capsule height override applied while a specific animation clip is active (e.g., Slide / Crawl).
    /// </summary>
    [System.Serializable]
    public struct CadenceCapsuleOverride
    {
        [Tooltip("If enabled, smoothly adjusts the motor capsule height while this clip plays.")]
        public bool overrideHeight;

        [Tooltip("Target capsule height in meters while this clip plays.")]
        [Min(0.3f)]
        public float targetHeight;
    }
}
