using UnityEngine;

namespace Cadence
{
    /// <summary>
    /// Reusable surface capability profile defining how characters interact with geometry
    /// (wall-running, climbing, crawling, vaulting, sliding, friction, and custom surface tags).
    /// Create via Assets &gt; Create &gt; Cadence &gt; Surface Profile.
    /// </summary>
    [CreateAssetMenu(fileName = "SurfaceProfile", menuName = "Cadence/Surface Profile", order = 10)]
    public class CadenceSurfaceProfile : ScriptableObject
    {
        [Header("Identification")]
        [Tooltip("Optional tag for footsteps, VFX, or audio (e.g., Concrete, Metal, Wood, Ice).")]
        public string surfaceTag = "Default";

        [Header("Traversal Capabilities")]
        [Tooltip("Can characters run sideways along this vertical wall?")]
        public bool wallRunnable;

        [Tooltip("Can characters climb vertically and mantle ledges on this surface?")]
        public bool climbable;

        [Tooltip("Marks low tunnels or vents where the character must crouch/crawl.")]
        public bool crawlable;

        [Tooltip("Marks waist-high obstacles that can be vaulted over.")]
        public bool vaultable;

        [Tooltip("Can characters slide smoothly across this surface?")]
        public bool slideSurface = true;

        [Header("Movement Modifiers")]
        [Tooltip("Multiplier applied to horizontal wall-run speed on this wall.")]
        [Range(0.2f, 3f)]
        public float wallRunSpeedMultiplier = 1f;

        [Tooltip("Multiplier applied to climbing speed on this wall.")]
        [Range(0.2f, 3f)]
        public float climbSpeedMultiplier = 1f;

        [Tooltip("Speed multiplier during slides (e.g., > 1 for ice/mud ramps, < 1 for gravel).")]
        [Range(0.2f, 3f)]
        public float slideSpeedMultiplier = 1f;

        [Tooltip("Ground friction multiplier used for deceleration.")]
        [Range(0.05f, 3f)]
        public float frictionMultiplier = 1f;
    }
}
