using UnityEngine;

namespace Cadence
{
    /// <summary>
    /// Stable capsule-space wall sensor that separates traversal STATE detection from animated bone IK rays.
    /// Continuously tracks Left, Right, and Head-On vertical walls (with self-collider exclusion)
    /// and exposes surface tags and approach angle so the controller can seamlessly choose between
    /// a headfirst wall-run-up entry vs. a glancing left/right wall-run.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [AddComponentMenu("Cadence/Cadence Wall Sensor")]
    public class CadenceWallSensor : MonoBehaviour
    {
        [Header("Probe Settings")]
        [Tooltip("Height fraction along the capsule where side/front wall probes originate.")]
        [Range(0.2f, 0.9f)] public float probeHeightRatio = 0.6f;

        [Tooltip("Horizontal reach distance for left and right side wall probes.")]
        [Range(0.4f, 1.8f)] public float sideProbeDistance = 0.8f;

        [Tooltip("Forward reach distance for head-on wall detection.")]
        [Range(0.4f, 2.0f)] public float forwardProbeDistance = 0.95f;

        [Tooltip("Minimum dot product between move direction and -wallNormal to count as a headfirst approach.")]
        [Range(0.3f, 0.98f)] public float headOnDotThreshold = 0.7f;

        [Tooltip("Layers considered solid walls.")]
        public LayerMask wallMask = ~0;

        [Header("Debug")]
        public bool drawGizmos = true;

        public bool HasLeftWall { get; private set; }
        public bool HasRightWall { get; private set; }
        public bool HasHeadOnWall { get; private set; }

        public RaycastHit LeftHit { get; private set; }
        public RaycastHit RightHit { get; private set; }
        public RaycastHit ForwardHit { get; private set; }

        public CadenceSurface LeftSurface { get; private set; }
        public CadenceSurface RightSurface { get; private set; }
        public CadenceSurface ForwardSurface { get; private set; }

        /// <summary>Dot product of character forward against -ForwardHit.normal (1.0 = dead-on perpendicular).</summary>
        public float HeadOnApproachDot { get; private set; }

        private CadenceKinematicMotor motor;

        private void Awake()
        {
            motor = GetComponent<CadenceKinematicMotor>();
        }

        private void Update()
        {
            Refresh();
        }

        /// <summary>Updates all three capsule-space wall probes immediately.</summary>
        public void Refresh()
        {
            float h = motor != null ? motor.CurrentHeight : 1.8f;
            Vector3 origin = transform.position + Vector3.up * (h * probeHeightRatio);

            HasLeftWall = CastVerticalWall(origin, -transform.right, sideProbeDistance, out RaycastHit lHit, out CadenceSurface lSurf);
            LeftHit = lHit;
            LeftSurface = lSurf;

            HasRightWall = CastVerticalWall(origin, transform.right, sideProbeDistance, out RaycastHit rHit, out CadenceSurface rSurf);
            RightHit = rHit;
            RightSurface = rSurf;

            bool fwd = CastVerticalWall(origin, transform.forward, forwardProbeDistance, out RaycastHit fHit, out CadenceSurface fSurf);
            ForwardHit = fHit;
            ForwardSurface = fSurf;
            if (fwd)
            {
                HeadOnApproachDot = Vector3.Dot(transform.forward, -fHit.normal);
                HasHeadOnWall = HeadOnApproachDot >= headOnDotThreshold;
            }
            else
            {
                HeadOnApproachDot = 0f;
                HasHeadOnWall = false;
            }
        }

        private bool CastVerticalWall(
            Vector3 origin,
            Vector3 dir,
            float dist,
            out RaycastHit closestHit,
            out CadenceSurface surface)
        {
            RaycastHit[] hits = Physics.RaycastAll(origin, dir, dist, wallMask, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            closestHit = default;
            surface = null;
            bool found = false;

            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null) continue;
                if (h.collider.transform == transform || h.collider.transform.IsChildOf(transform)) continue;
                if (Mathf.Abs(h.normal.y) >= 0.35f) continue;

                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    closestHit = h;
                    surface = CadenceSurface.FindOnCollider(h.collider);
                    found = true;
                }
            }

            return found;
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawGizmos) return;
            float h = motor != null && Application.isPlaying ? motor.CurrentHeight : 1.8f;
            Vector3 origin = transform.position + Vector3.up * (h * probeHeightRatio);

            Gizmos.color = HasLeftWall ? Color.cyan : new Color(0.5f, 0.5f, 0.5f, 0.6f);
            Gizmos.DrawLine(origin, origin - transform.right * sideProbeDistance);

            Gizmos.color = HasRightWall ? Color.cyan : new Color(0.5f, 0.5f, 0.5f, 0.6f);
            Gizmos.DrawLine(origin, origin + transform.right * sideProbeDistance);

            Gizmos.color = HasHeadOnWall ? Color.yellow : new Color(0.5f, 0.5f, 0.5f, 0.6f);
            Gizmos.DrawLine(origin, origin + transform.forward * forwardProbeDistance);
        }
    }
}
