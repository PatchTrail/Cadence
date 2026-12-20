using System.Collections.Generic;
using UnityEngine;

namespace Cadence
{
    /// <summary>
    /// Inspector-friendly configuration for playing a single AnimationClip through <see cref="CadenceAnimator"/>.
    /// Includes fade duration, speed, priority, root-motion blend, optional capsule override, and NotifyState windows.
    /// </summary>
    [System.Serializable]
    public class CadenceClipConfig
    {
        [Header("Clip")]
        [Tooltip("AnimationClip to play.")]
        public AnimationClip clip;

        [Tooltip("Playback speed multiplier.")]
        [Range(0.1f, 3f)]
        public float speed = 1f;

        [Tooltip("Crossfade duration in seconds when entering this clip.")]
        [Range(0f, 1f)]
        public float fadeDuration = 0.15f;

        [Tooltip("Whether the clip loops continuously.")]
        public bool loop;

        [Header("Priority & Motion")]
        [Tooltip("Interrupt priority for this clip.")]
        public CadencePriority priority = CadencePriority.Locomotion;

        [Tooltip("0 = code/velocity-driven movement only, 1 = full root motion swept through the capsule (zero snap-back).")]
        [Range(0f, 1f)]
        public float rootMotionWeight;

        [Tooltip("Optional capsule height override while this clip is playing (e.g., slide or crawl).")]
        public CadenceCapsuleOverride capsuleOverride = new CadenceCapsuleOverride { overrideHeight = false, targetHeight = 1.0f };

        [Header("Notify State Windows")]
        [Tooltip("Time-range callbacks (OnBegin, OnTick, OnEnd) fired automatically while this clip plays.")]
        public List<CadenceNotifyWindow> notifyWindows = new List<CadenceNotifyWindow>();

        public bool IsValid => clip != null;
    }
}
