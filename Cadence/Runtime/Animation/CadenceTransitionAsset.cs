using UnityEngine;

namespace Cadence
{
    /// <summary>
    /// Reusable <see cref="ScriptableObject"/> transition config (inspired by Animancer Transition Assets).
    /// Define clip, speed, fade, loop, priority, root-motion weight, capsule override, and NotifyState
    /// windows once and share across multiple characters or gameplay scripts.
    /// Create via Assets &gt; Create &gt; Cadence &gt; Transition Asset.
    /// </summary>
    [CreateAssetMenu(fileName = "NewTransition", menuName = "Cadence/Transition Asset", order = 5)]
    public class CadenceTransitionAsset : ScriptableObject
    {
        [Tooltip("Shared clip transition configuration.")]
        public CadenceClipConfig config = new CadenceClipConfig();

        /// <summary>True when a valid AnimationClip is assigned.</summary>
        public bool IsValid => config != null && config.IsValid;
    }
}
