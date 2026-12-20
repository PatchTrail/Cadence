using UnityEngine;

namespace Cadence
{
    /// <summary>
    /// Categories for contextual world objects and entities detected by <see cref="CadenceCharacterController"/>.
    /// </summary>
    public enum CadenceTargetKind
    {
        Interactable = 0,
        Enemy = 1,
        Ladder = 2,
        Zipline = 3,
        BouncePad = 4,
        Grabbable = 5,
        Custom = 100
    }

    /// <summary>
    /// Drop-in marker component for enemies, interactables, ladders, ziplines, bounce pads, and props.
    /// Detected by the controller's forward cone sensor so gameplay scripts immediately know
    /// what is in front of the player and can trigger context actions cleanly.
    /// </summary>
    [AddComponentMenu("Cadence/Cadence Target")]
    public class CadenceTarget : MonoBehaviour
    {
        [Header("Classification")]
        [Tooltip("High-level category for this target.")]
        public CadenceTargetKind kind = CadenceTargetKind.Interactable;

        [Tooltip("Optional custom tag string (e.g., 'Door', 'Boss', 'GrappleAnchor').")]
        public string targetTag = "";

        [Tooltip("Optional display label for UI prompts (e.g., 'Open Door', 'Finisher').")]
        public string promptLabel = "";

        [Header("Selection")]
        [Tooltip("Higher priority wins when multiple targets fall inside the sensor cone.")]
        public int priority = 0;

        [Tooltip("World-space offset added to transform.position as the sensor aim/focus point.")]
        public Vector3 focusOffset = new Vector3(0f, 1.0f, 0f);

        [Tooltip("Maximum distance at which this target can be detected (0 = use controller default).")]
        [Min(0f)]
        public float maxDetectDistance = 0f;

        /// <summary>World-space focus point used by distance/angle checks and UI markers.</summary>
        public Vector3 FocusPoint => transform.TransformPoint(focusOffset);
    }
}
