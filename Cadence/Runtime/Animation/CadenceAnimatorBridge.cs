using UnityEngine;

namespace Cadence
{
    /// <summary>
    /// Lightweight forwarding bridge placed on a child model GameObject that owns the <see cref="Animator"/>
    /// (for example: <c>Vex_Player</c> root &rarr; <c>Vex_Model</c> child with Animator).
    /// Unity only invokes <c>OnAnimatorMove</c> on MonoBehaviours sharing the Animator's GameObject;
    /// this bridge forwards root motion deltas cleanly up to <see cref="CadenceAnimator"/> on the root.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    [AddComponentMenu("Cadence/Cadence Animator Bridge")]
    public class CadenceAnimatorBridge : MonoBehaviour
    {
        private Animator animator;
        private CadenceAnimator cadenceAnimator;

        /// <summary>
        /// Connects this bridge to its owning <see cref="CadenceAnimator"/>.
        /// </summary>
        public void Bind(CadenceAnimator owner)
        {
            if (animator == null) animator = GetComponent<Animator>();
            cadenceAnimator = owner;
        }

        private void Awake()
        {
            animator = GetComponent<Animator>();
            if (cadenceAnimator == null)
            {
                cadenceAnimator = GetComponentInParent<CadenceAnimator>();
            }
        }

        private void OnAnimatorMove()
        {
            if (cadenceAnimator != null && animator != null)
            {
                cadenceAnimator.HandleAnimatorMove(animator.deltaPosition, animator.deltaRotation);
            }
        }
    }
}
