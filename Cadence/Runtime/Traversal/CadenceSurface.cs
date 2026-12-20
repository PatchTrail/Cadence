using UnityEngine;

namespace Cadence
{
    /// <summary>
    /// Drop-in component placed on level geometry (walls, ramps, ledges, vents) to tell Cadence
    /// how characters are allowed to traverse it. Assign a reusable <see cref="CadenceSurfaceProfile"/>
    /// or use the inline flags for quick one-off tweaks.
    /// </summary>
    [AddComponentMenu("Cadence/Cadence Surface")]
    public class CadenceSurface : MonoBehaviour
    {
        [Header("Profile (Optional)")]
        [Tooltip("If assigned, overrides the inline flags below so multiple walls share one editable asset.")]
        public CadenceSurfaceProfile profile;

        [Header("Inline Flags (Used When No Profile Is Assigned)")]
        public string surfaceTag = "Default";
        public bool wallRunnable;
        public bool climbable;
        public bool crawlable;
        public bool vaultable;
        public bool slideSurface = true;

        [Header("Inline Modifiers")]
        [Range(0.2f, 3f)] public float wallRunSpeedMultiplier = 1f;
        [Range(0.2f, 3f)] public float climbSpeedMultiplier = 1f;
        [Range(0.2f, 3f)] public float slideSpeedMultiplier = 1f;
        [Range(0.05f, 3f)] public float frictionMultiplier = 1f;

        public string SurfaceTag => profile != null ? profile.surfaceTag : surfaceTag;
        public bool IsWallRunnable => profile != null ? profile.wallRunnable : wallRunnable;
        public bool IsClimbable => profile != null ? profile.climbable : climbable;
        public bool IsCrawlable => profile != null ? profile.crawlable : crawlable;
        public bool IsVaultable => profile != null ? profile.vaultable : vaultable;
        public bool IsSlideSurface => profile != null ? profile.slideSurface : slideSurface;

        public float WallRunSpeedMultiplier => profile != null ? profile.wallRunSpeedMultiplier : wallRunSpeedMultiplier;
        public float ClimbSpeedMultiplier => profile != null ? profile.climbSpeedMultiplier : climbSpeedMultiplier;
        public float SlideSpeedMultiplier => profile != null ? profile.slideSpeedMultiplier : slideSpeedMultiplier;
        public float FrictionMultiplier => profile != null ? profile.frictionMultiplier : frictionMultiplier;

        /// <summary>
        /// Helper to look up a <see cref="CadenceSurface"/> on a collider or its parent hierarchy.
        /// </summary>
        public static CadenceSurface FindOnCollider(Collider col)
        {
            if (col == null) return null;
            return col.GetComponentInParent<CadenceSurface>();
        }
    }
}
