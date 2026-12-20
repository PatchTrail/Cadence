using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Cadence
{
    /// <summary>
    /// Threshold entry inside a <see cref="CadenceLinearMixer"/> (e.g., 0 = Idle, 0.5 = Walk, 1.0 = Sprint).
    /// </summary>
    [System.Serializable]
    public struct CadenceMixerThreshold
    {
        public AnimationClip clip;
        public float threshold;
        [Range(0.1f, 3f)] public float speed;

        public CadenceMixerThreshold(AnimationClip clip, float threshold, float speed = 1f)
        {
            this.clip = clip;
            this.threshold = threshold;
            this.speed = speed;
        }
    }

    /// <summary>
    /// Clean-room 1D Playables Blend Mixer (inspired by Animancer LinearMixerState).
    /// Smoothly blends multiple AnimationClips by a single scalar parameter (such as movement speed)
    /// with optional damping and automatic sorting by threshold.
    /// </summary>
    public class CadenceLinearMixer
    {
        public AnimationMixerPlayable Mixer { get; }
        public float Parameter { get; private set; }
        public float DampingSpeed { get; set; } = 10f;

        private readonly List<CadenceMixerThreshold> entries = new List<CadenceMixerThreshold>();
        private readonly List<AnimationClipPlayable> playables = new List<AnimationClipPlayable>();
        private float targetParameter;

        public CadenceLinearMixer(PlayableGraph graph, IEnumerable<CadenceMixerThreshold> thresholds)
        {
            if (thresholds != null)
            {
                entries.AddRange(thresholds);
            }
            entries.RemoveAll(e => e.clip == null);
            entries.Sort((a, b) => a.threshold.CompareTo(b.threshold));

            Mixer = AnimationMixerPlayable.Create(graph, entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                var playable = AnimationClipPlayable.Create(graph, entry.clip);
                playable.SetSpeed(Mathf.Max(0.05f, entry.speed));
                graph.Connect(playable, 0, Mixer, i);
                Mixer.SetInputWeight(i, i == 0 ? 1f : 0f);
                playables.Add(playable);
            }
        }

        /// <summary>Sets the desired scalar blend parameter (e.g., speed in m/s or normalized [0..1]).</summary>
        public void SetParameter(float value, bool immediate = false)
        {
            targetParameter = value;
            if (immediate)
            {
                Parameter = value;
                ApplyWeights();
            }
        }

        /// <summary>Advances parameter damping and updates mixer input weights.</summary>
        public void Tick(float deltaTime)
        {
            if (entries.Count == 0) return;
            Parameter = Mathf.Lerp(Parameter, targetParameter, Mathf.Clamp01(DampingSpeed * deltaTime));
            ApplyWeights();
        }

        private void ApplyWeights()
        {
            int count = entries.Count;
            if (count == 0) return;
            if (count == 1)
            {
                Mixer.SetInputWeight(0, 1f);
                return;
            }

            for (int i = 0; i < count; i++)
            {
                Mixer.SetInputWeight(i, 0f);
            }

            if (Parameter <= entries[0].threshold)
            {
                Mixer.SetInputWeight(0, 1f);
                return;
            }
            if (Parameter >= entries[count - 1].threshold)
            {
                Mixer.SetInputWeight(count - 1, 1f);
                return;
            }

            for (int i = 0; i < count - 1; i++)
            {
                float a = entries[i].threshold;
                float b = entries[i + 1].threshold;
                if (Parameter >= a && Parameter <= b)
                {
                    float t = Mathf.Approximately(a, b) ? 0f : (Parameter - a) / (b - a);
                    Mixer.SetInputWeight(i, 1f - t);
                    Mixer.SetInputWeight(i + 1, t);
                    return;
                }
            }
        }

        public void Destroy()
        {
            for (int i = 0; i < playables.Count; i++)
            {
                if (playables[i].IsValid()) playables[i].Destroy();
            }
            playables.Clear();
            if (Mixer.IsValid()) Mixer.Destroy();
        }
    }
}
