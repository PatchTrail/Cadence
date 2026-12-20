using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Cadence
{
    /// <summary>
    /// Clean-room Playables animation engine supporting layered blending with runtime <see cref="BodyRegion"/> masks,
    /// child-Animator bridging (<see cref="CadenceAnimatorBridge"/>), priority-based interrupts,
    /// NotifyState time windows, guaranteed OnEnd callbacks, and zero snap-back root-motion forwarding.
    /// </summary>
    [AddComponentMenu("Cadence/Cadence Animator")]
    public class CadenceAnimator : MonoBehaviour
    {
        [Header("Animator Reference")]
        [Tooltip("Optional explicit Animator (same GameObject or child model like Vex_Model). Auto-detected if empty.")]
        public Animator targetAnimator;

        [Header("Root Motion")]
        [Tooltip("If enabled, OnAnimatorMove deltas are forwarded to the attached ICadenceRootMotionReceiver instead of snapping back.")]
        public bool forwardRootMotion = true;

        [Tooltip("Optional override multiplier for global root motion strength.")]
        [Range(0f, 2f)]
        public float rootMotionScale = 1f;

        [Header("Debug")]
        [Tooltip("Log NotifyState window events and play calls to the Console.")]
        public bool verboseLogging;

        /// <summary>Fired when a NotifyState window starts (tag, normalizedProgress).</summary>
        public event Action<string, float> OnNotifyBegin;

        /// <summary>Fired every frame while inside a NotifyState window (tag, normalizedProgress).</summary>
        public event Action<string, float> OnNotifyTick;

        /// <summary>Fired when a NotifyState window exits or is interrupted (tag).</summary>
        public event Action<string> OnNotifyEnd;

        public Animator Animator { get; private set; }
        public PlayableGraph Graph { get; private set; }
        public IReadOnlyList<CadenceLayer> Layers => layers;

        /// <summary>Blended root motion weight across active layers (primarily base layer 0).</summary>
        public float CurrentRootMotionWeight { get; private set; }

        /// <summary>Optional capsule override from the primary active clip on layer 0.</summary>
        public CadenceCapsuleOverride CurrentCapsuleOverride { get; private set; }

        private AnimationLayerMixerPlayable layerMixer;
        private readonly List<CadenceLayer> layers = new List<CadenceLayer>();
        private readonly Dictionary<string, CadenceLayer> layersByName = new Dictionary<string, CadenceLayer>();
        private ICadenceRootMotionReceiver rootMotionReceiver;
        private bool isGraphInitialized;

        private void Awake()
        {
            ResolveAnimatorAndBridge();
            rootMotionReceiver = GetComponent<ICadenceRootMotionReceiver>();
            EnsureGraph();
        }

        private void OnEnable()
        {
            EnsureGraph();
            if (Graph.IsValid())
            {
                Graph.Play();
            }
        }

        private void OnDisable()
        {
            if (Graph.IsValid())
            {
                Graph.Stop();
            }
        }

        private void OnDestroy()
        {
            if (Graph.IsValid())
            {
                Graph.Destroy();
            }
            isGraphInitialized = false;
        }

        private void Update()
        {
            if (!isGraphInitialized || !Graph.IsValid())
            {
                return;
            }

            float dt = Time.deltaTime;
            for (int i = 0; i < layers.Count; i++)
            {
                layers[i].Tick(dt);
                layerMixer.SetInputWeight(i, layers[i].LayerWeight);
            }

            if (layers.Count > 0)
            {
                CurrentRootMotionWeight = layers[0].CurrentRootMotionWeight;
                CurrentCapsuleOverride = layers[0].ActiveConfig != null
                    ? layers[0].ActiveConfig.capsuleOverride
                    : default;
            }
        }

        /// <summary>
        /// Called directly by Unity when the Animator lives on this GameObject.
        /// For child Animators, <see cref="CadenceAnimatorBridge"/> forwards here instead.
        /// </summary>
        private void OnAnimatorMove()
        {
            if (Animator != null && Animator.gameObject == gameObject)
            {
                HandleAnimatorMove(Animator.deltaPosition, Animator.deltaRotation);
            }
        }

        /// <summary>
        /// Receives world-space root motion deltas from either this GameObject or a child <see cref="CadenceAnimatorBridge"/>
        /// and forwards them directly into the kinematic motor sweep (zero snap-back).
        /// </summary>
        public void HandleAnimatorMove(Vector3 deltaPosition, Quaternion deltaRotation)
        {
            if (!forwardRootMotion)
            {
                return;
            }

            if (rootMotionReceiver == null)
            {
                rootMotionReceiver = GetComponent<ICadenceRootMotionReceiver>();
            }

            if (rootMotionReceiver != null && CurrentRootMotionWeight > 0.001f)
            {
                rootMotionReceiver.ReceiveRootMotionDelta(
                    deltaPosition * rootMotionScale,
                    deltaRotation,
                    CurrentRootMotionWeight);
            }
        }

        /// <summary>
        /// Assigns or replaces the root motion receiver (e.g., <see cref="CadenceKinematicMotor"/>).
        /// </summary>
        public void SetRootMotionReceiver(ICadenceRootMotionReceiver receiver)
        {
            rootMotionReceiver = receiver;
        }

        /// <summary>
        /// Creates the PlayableGraph and default Base layer (index 0) if not yet initialized.
        /// </summary>
        public void EnsureGraph()
        {
            if (isGraphInitialized && Graph.IsValid())
            {
                return;
            }

            ResolveAnimatorAndBridge();
            if (Animator == null)
            {
                return;
            }

            Graph = PlayableGraph.Create($"Cadence_{gameObject.name}");
            Graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

            layerMixer = AnimationLayerMixerPlayable.Create(Graph, 0);
            var output = AnimationPlayableOutput.Create(Graph, "Animation", Animator);
            output.SetSourcePlayable(layerMixer);

            layers.Clear();
            layersByName.Clear();
            AddLayer("Base", null, false, 1f);

            Graph.Play();
            isGraphInitialized = true;
        }

        /// <summary>
        /// Adds a new Playables layer (supports AvatarMask and Additive blending).
        /// </summary>
        public CadenceLayer AddLayer(string layerName, AvatarMask mask = null, bool isAdditive = false, float initialWeight = 1f)
        {
            int index = layers.Count;
            var layer = new CadenceLayer(
                Graph,
                index,
                layerName,
                mask,
                isAdditive,
                initialWeight,
                HandleNotifyBegin,
                HandleNotifyTick,
                HandleNotifyEnd);

            layerMixer.SetInputCount(index + 1);
            Graph.Connect(layer.Mixer, 0, layerMixer, index);
            layerMixer.SetInputWeight(index, initialWeight);
            layerMixer.SetLayerAdditive((uint)index, isAdditive);
            if (mask != null)
            {
                layerMixer.SetLayerMaskFromAvatarMask((uint)index, mask);
            }

            layers.Add(layer);
            if (!string.IsNullOrEmpty(layerName))
            {
                layersByName[layerName] = layer;
            }
            return layer;
        }

        /// <summary>
        /// Finds a named layer, creating it with the given <see cref="BodyRegion"/> mask if absent.
        /// </summary>
        public CadenceLayer GetOrCreateLayer(string layerName, BodyRegion region = BodyRegion.FullBody, bool isAdditive = false)
        {
            EnsureGraph();
            if (layersByName.TryGetValue(layerName, out CadenceLayer existing))
            {
                return existing;
            }

            AvatarMask mask = CadenceBodyMask.GetMask(region);
            return AddLayer(layerName, mask, isAdditive, 0f);
        }

        /// <summary>
        /// Returns the layer at <paramref name="index"/>, creating empty layers up to that index if needed.
        /// </summary>
        public CadenceLayer GetLayer(int index)
        {
            EnsureGraph();
            while (layers.Count <= index)
            {
                AddLayer($"Layer {layers.Count}", null, false, 0f);
            }
            return layers[index];
        }

        /// <summary>
        /// Plays a reusable <see cref="CadenceTransitionAsset"/> on the specified layer index.
        /// </summary>
        public bool Play(CadenceTransitionAsset asset, int layerIndex = 0, Action onEnd = null, bool forceInterrupt = false)
        {
            return asset != null && asset.IsValid && Play(asset.config, layerIndex, onEnd, forceInterrupt);
        }

        /// <summary>
        /// Plays a <see cref="CadenceClipConfig"/> on the specified layer index.
        /// </summary>
        public bool Play(CadenceClipConfig config, int layerIndex = 0, Action onEnd = null, bool forceInterrupt = false)
        {
            if (config == null || !config.IsValid)
            {
                return false;
            }

            EnsureGraph();
            if (!isGraphInitialized) return false;

            int layerCountBefore = layers.Count;
            var layer = GetLayer(layerIndex);
            bool layerAutoCreated = layers.Count > layerCountBefore;
            bool started = layer.Play(config, onEnd, forceInterrupt);

            // GetLayer() creates missing layers at weight 0; fade up so the clip is visible.
            if (started && layerAutoCreated && layerIndex > 0)
            {
                layer.SetWeight(1f, config.fadeDuration);
            }

            if (started && verboseLogging)
            {
                Debug.Log($"[Cadence] Layer {layerIndex} -> {config.clip.name} (RM={config.rootMotionWeight:0.00}, Prio={config.priority})", this);
            }
            return started;
        }

        /// <summary>
        /// One-line masked overlay playback: creates/reuses a named layer with the requested <see cref="BodyRegion"/> mask,
        /// fades it in, plays the clip, and automatically fades the layer back to 0 when a non-looping clip finishes.
        /// </summary>
        public bool PlayMasked(
            CadenceClipConfig config,
            string layerName,
            BodyRegion region,
            bool isAdditive = false,
            Action onEnd = null,
            bool forceInterrupt = false)
        {
            if (config == null || !config.IsValid)
            {
                return false;
            }

            var layer = GetOrCreateLayer(layerName, region, isAdditive);
            float fade = Mathf.Max(0.05f, config.fadeDuration);

            bool started = layer.Play(config, () =>
            {
                if (!config.loop)
                {
                    layer.SetWeight(0f, fade);
                }
                onEnd?.Invoke();
            }, forceInterrupt);

            if (started)
            {
                layer.SetWeight(1f, fade);
                if (verboseLogging)
                {
                    Debug.Log($"[Cadence] Masked '{layerName}' ({region}) -> {config.clip.name}", this);
                }
            }
            return started;
        }

        /// <summary>
        /// Releases the priority lock on a layer so lower-priority locomotion clips can take over immediately.
        /// </summary>
        public void ReleaseLayerPriority(int layerIndex = 0)
        {
            if (layerIndex >= 0 && layerIndex < layers.Count)
            {
                layers[layerIndex].ReleasePriority();
            }
        }

        private void ResolveAnimatorAndBridge()
        {
            if (targetAnimator != null)
            {
                Animator = targetAnimator;
            }
            else
            {
                Animator = GetComponent<Animator>();
                if (Animator == null)
                {
                    Animator = GetComponentInChildren<Animator>();
                }
            }

            if (Animator == null)
            {
                return;
            }

            // If Animator lives on a child model (e.g., Vex_Model), auto-attach and bind the forwarding bridge.
            if (Animator.gameObject != gameObject)
            {
                var bridge = Animator.GetComponent<CadenceAnimatorBridge>();
                if (bridge == null)
                {
                    bridge = Animator.gameObject.AddComponent<CadenceAnimatorBridge>();
                }
                bridge.Bind(this);
            }
        }

        private void HandleNotifyBegin(string tag, float progress)
        {
            if (verboseLogging) Debug.Log($"[Cadence] Notify BEGIN '{tag}' ({progress:0.00})", this);
            OnNotifyBegin?.Invoke(tag, progress);
        }

        private void HandleNotifyTick(string tag, float progress)
        {
            OnNotifyTick?.Invoke(tag, progress);
        }

        private void HandleNotifyEnd(string tag)
        {
            if (verboseLogging) Debug.Log($"[Cadence] Notify END '{tag}'", this);
            OnNotifyEnd?.Invoke(tag);
        }
    }
}
