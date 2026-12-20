using UnityEditor;
using UnityEngine;

namespace Cadence.Editor
{
    [CustomEditor(typeof(CadenceSurface))]
    public class CadenceSurfaceEditor : UnityEditor.Editor
    {
        private static readonly Color WallRunColor = new Color(0.2f, 0.85f, 1f, 0.85f);
        private static readonly Color ClimbColor = new Color(1f, 0.55f, 0.15f, 0.85f);
        private static readonly Color CrawlColor = new Color(0.75f, 0.35f, 1f, 0.85f);
        private static readonly Color VaultColor = new Color(1f, 0.9f, 0.2f, 0.85f);

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
        private static void DrawGizmo(CadenceSurface surface, GizmoType gizmoType)
        {
            var col = surface.GetComponent<Collider>();
            if (col == null) return;

            bool selected = (gizmoType & GizmoType.Selected) != 0;
            Color color;
            if (surface.IsWallRunnable) color = WallRunColor;
            else if (surface.IsClimbable) color = ClimbColor;
            else if (surface.IsCrawlable) color = CrawlColor;
            else if (surface.IsVaultable) color = VaultColor;
            else color = new Color(0.35f, 0.9f, 0.55f, 0.6f);

            color.a = selected ? 0.9f : 0.32f;
            Gizmos.color = color;
            Gizmos.DrawWireCube(col.bounds.center, col.bounds.size + Vector3.one * 0.02f);
        }
    }
}
