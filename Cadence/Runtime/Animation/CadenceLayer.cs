using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Cadence
{
    /// <summary>
    /// Represents a single Playables animation layer with smooth crossfading, priority checks,
    /// NotifyState windows, and completion callbacks.
    /// </summary>
    public class CadenceLayer
    {
        public int Index { get; }
        public string Name { get; }
        public AvatarMask Mask { get; }
        public bool IsAdditive { get; }
        public AnimationMixerPlayable Mixer { get; }

        public CadenceClipConfig ActiveConfig { get; private set; }
        public AnimationClip ActiveClip { get; private set; }
        public CadencePriority ActivePriority { get; private set; } = CadencePriority.Idle;
        public float LayerWeight { get; private set; } = 1f;
        public float TargetLayerWeight { get; private set; } = 1f;
        public float CurrentRootMotionWeight { get; private set; }
        public float NormalizedTime { get; private set; }

        private struct Slot
        {
            public AnimationClipPlayable Playable;
            public CadenceClipConfig Config;
            public float Weight;
            public float TargetWeight;
            public float FadeSpeed;
            public bool EndFired;
            public Action OnEnd;
        }

        private readonly PlayableGraph graph;
        private readonly List<Slot> slots = new List<Slot>(4);
        private readonly HashSet<int> activeWindowIndices = new HashSet<int>();
        private float layerFadeSpeed = 10f;

        private Action<string, float> onNotifyBegin;
        private Action<string, float> onNotifyTick;
        private Action<string> onNotifyEnd;

        public CadenceLayer(
            PlayableGraph graph,
            int index,
            string name,
            AvatarMask mask,
            bool isAdditive,
            float initialWeight,
            Action<string, float> onNotifyBegin,
            Action<string, float> onNotifyTick,
            Action<string> onNotifyEnd)
        {
            this.graph = graph;
            Index = index;
            Name = name;
            Mask = mask;
            IsAdditive = isAdditive;
            LayerWeight = initialWeight;
            TargetLayerWeight = initialWeight;
            this.onNotifyBegin = onNotifyBegin;
            this.onNotifyTick = onNotifyTick;
            this.onNotifyEnd = onNotifyEnd;

            Mixer = AnimationMixerPlayable.Create(graph, 0);
        }

        /// <summary>
        /// Smoothly fades this layer's overall blend weight toward <paramref name="weight"/>.
        /// </summary>
        public void SetWeight(float weight, float fadeDuration = 0.15f)
        {
            TargetLayerWeight = Mathf.Clamp01(weight);
            layerFadeSpeed = fadeDuration > 1e-4f ? 1f / fadeDuration : 1000f;
        }

        /// <summary>
        /// Plays a clip configuration on this layer if priority allows (or if <paramref name="forceInterrupt"/> is true).
        /// </summary>
        public bool Play(CadenceClipConfig config, Action onEnd = null, bool forceInterrupt = false)
        {
            if (config == null || config.clip == null)
            {
                return false;
            }

            if (!forceInterrupt && ActiveClip != null && config.priority < ActivePriority)
            {
                return false;
            }

            // If the exact same clip is already playing at full weight and looping, keep it running seamlessly.
            if (!forceInterrupt && ActiveClip == config.clip && config.loop)
            {
                ActiveConfig = config;
                ActivePriority = config.priority;
                return true;
            }

            EndAllActiveNotifyWindows();

            float fade = Mathf.Max(0f, config.fadeDuration);
            float fadeSpeed = fade > 1e-4f ? 1f / fade : 1000f;

            // Fade out all existing slots on this layer.
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                s.TargetWeight = 0f;
                s.FadeSpeed = fadeSpeed;
                slots[i] = s;
            }

            var playable = AnimationClipPlayable.Create(graph, config.clip);
            playable.SetSpeed(config.speed);
            playable.SetApplyFootIK(true);
            playable.SetTime(0d);
            playable.SetDone(false);

            int inputIndex = Mixer.AddInput(playable, 0, fade <= 1e-4f ? 1f : 0f);
            float startWeight = fade <= 1e-4f ? 1f : 0f;
            Mixer.SetInputWeight(inputIndex, startWeight);

            slots.Add(new Slot
            {
                Playable = playable,
                Config = config,
                Weight = startWeight,
                TargetWeight = 1f,
                FadeSpeed = fadeSpeed,
                EndFired = false,
                OnEnd = onEnd
            });

            ActiveConfig = config;
            ActiveClip = config.clip;
            ActivePriority = config.priority;
            NormalizedTime = 0f;
            CurrentRootMotionWeight = config.rootMotionWeight;
            return true;
        }

        /// <summary>
        /// Clears the active action priority back to Idle (useful when exiting a one-shot action).
        /// </summary>
        public void ReleasePriority()
        {
            ActivePriority = CadencePriority.Idle;
        }

        /// <summary>
        /// Advances fades, normalizes mixer weights, dispatches NotifyState windows and End callbacks,
        /// and prunes finished zero-weight playables.
        /// </summary>
        public void Tick(float deltaTime)
        {
            LayerWeight = Mathf.MoveTowards(LayerWeight, TargetLayerWeight, layerFadeSpeed * deltaTime);

            float weightSum = 0f;
            float rmWeightSum = 0f;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];

                // Playables only loop a clip if the clip asset's own Loop Time flag is set, so honor
                // CadenceClipConfig.loop by wrapping time manually (predicting this frame's advance).
                if (s.Config.loop && s.Config.clip != null && s.Config.clip.length > 1e-5f)
                {
                    double length = s.Config.clip.length;
                    double t = s.Playable.GetTime();
                    if (t + deltaTime * s.Config.speed >= length)
                    {
                        s.Playable.SetTime(System.Math.Max(0d, t + deltaTime * s.Config.speed - length));
                    }
                }

                s.Weight = Mathf.MoveTowards(s.Weight, s.TargetWeight, s.FadeSpeed * deltaTime);
                slots[i] = s;
                weightSum += s.Weight;
                rmWeightSum += s.Weight * s.Config.rootMotionWeight;
            }

            if (weightSum > 1e-5f)
            {
                CurrentRootMotionWeight = rmWeightSum / weightSum;
            }
            else
            {
                CurrentRootMotionWeight = 0f;
            }

            // Apply normalized weights and evaluate events on the newest active slot.
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                float normalizedW = weightSum > 1e-5f ? s.Weight / weightSum : 0f;
                Mixer.SetInputWeight(i, normalizedW);

                // Only the newest clip has a target weight above 0 (Play() zeroes the rest), and slot order is
                // not stable after swap-removal, so identify it by target weight rather than by index.
                bool isPrimary = s.TargetWeight > 0.5f;
                if (isPrimary && s.Config.clip != null && s.Config.clip.length > 1e-5f)
                {
                    float rawTime = (float)s.Playable.GetTime();
                    float length = s.Config.clip.length;
                    NormalizedTime = s.Config.loop ? Mathf.Repeat(rawTime / length, 1f) : Mathf.Clamp01(rawTime / length);

                    EvaluateNotifyWindows(s.Config, NormalizedTime);

                    if (!s.Config.loop && !s.EndFired && rawTime >= length - 0.001f)
                    {
                        s.EndFired = true;
                        slots[i] = s;
                        ActivePriority = CadencePriority.Idle;
                        s.OnEnd?.Invoke();
                    }
                }
            }

            // Prune faded-out slots from the end backwards to keep input indices valid.
            for (int i = slots.Count - 1; i >= 0; i--)
            {
                if (slots[i].TargetWeight <= 0f && slots[i].Weight <= 0.001f)
                {
                    RemoveSlotAt(i);
                }
            }
        }

        private void EvaluateNotifyWindows(CadenceClipConfig config, float normTime)
        {
            if (config.notifyWindows == null || config.notifyWindows.Count == 0)
            {
                return;
            }

            for (int w = 0; w < config.notifyWindows.Count; w++)
            {
                var win = config.notifyWindows[w];
                bool inside = normTime >= win.startNormalizedTime && normTime <= win.endNormalizedTime;
                bool wasInside = activeWindowIndices.Contains(w);

                if (inside && !wasInside)
                {
                    activeWindowIndices.Add(w);
                    float span = Mathf.Max(1e-4f, win.endNormalizedTime - win.startNormalizedTime);
                    float progress = Mathf.Clamp01((normTime - win.startNormalizedTime) / span);
                    onNotifyBegin?.Invoke(win.tag, progress);
                }
                else if (inside && wasInside)
                {
                    float span = Mathf.Max(1e-4f, win.endNormalizedTime - win.startNormalizedTime);
                    float progress = Mathf.Clamp01((normTime - win.startNormalizedTime) / span);
                    onNotifyTick?.Invoke(win.tag, progress);
                }
                else if (!inside && wasInside)
                {
                    activeWindowIndices.Remove(w);
                    onNotifyEnd?.Invoke(win.tag);
                }
            }
        }

        private void EndAllActiveNotifyWindows()
        {
            if (ActiveConfig?.notifyWindows != null)
            {
                foreach (int w in activeWindowIndices)
                {
                    if (w >= 0 && w < ActiveConfig.notifyWindows.Count)
                    {
                        onNotifyEnd?.Invoke(ActiveConfig.notifyWindows[w].tag);
                    }
                }
            }
            activeWindowIndices.Clear();
        }

        private void RemoveSlotAt(int index)
        {
            var playable = slots[index].Playable;
            int lastIndex = slots.Count - 1;

            if (index != lastIndex)
            {
                // Swap last input into the removed slot to keep Mixer inputs contiguous.
                var lastSlot = slots[lastIndex];
                graph.Disconnect(Mixer, lastIndex);
                graph.Disconnect(Mixer, index);
                graph.Connect(lastSlot.Playable, 0, Mixer, index);
                Mixer.SetInputWeight(index, lastSlot.Weight);
                slots[index] = lastSlot;
            }
            else
            {
                graph.Disconnect(Mixer, index);
            }

            Mixer.SetInputCount(lastIndex);
            slots.RemoveAt(lastIndex);
            if (playable.IsValid())
            {
                playable.Destroy();
            }
        }
    }
}
