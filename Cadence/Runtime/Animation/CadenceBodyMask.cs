using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cadence
{
    /// <summary>
    /// Humanoid body-region flags used to generate and cache <see cref="AvatarMask"/> assets at runtime
    /// without manually creating .mask files in the Project window.
    /// </summary>
    [Flags]
    public enum BodyRegion
    {
        None = 0,
        Root = 1 << 0,
        Body = 1 << 1,
        Head = 1 << 2,
        LeftLeg = 1 << 3,
        RightLeg = 1 << 4,
        LeftArm = 1 << 5,
        RightArm = 1 << 6,
        LeftFingers = 1 << 7,
        RightFingers = 1 << 8,
        LeftFootIK = 1 << 9,
        RightFootIK = 1 << 10,
        LeftHandIK = 1 << 11,
        RightHandIK = 1 << 12,

        // Convenience presets for everyday gameplay layering.
        Legs = LeftLeg | RightLeg | LeftFootIK | RightFootIK,
        Arms = LeftArm | RightArm | LeftFingers | RightFingers | LeftHandIK | RightHandIK,
        LeftArmAll = LeftArm | LeftFingers | LeftHandIK,
        RightArmAll = RightArm | RightFingers | RightHandIK,
        UpperBody = Body | Head | Arms,
        LowerBody = Root | Legs,
        FullBody = Root | Body | Head | Legs | Arms
    }

    /// <summary>
    /// Runtime factory and cache for <see cref="AvatarMask"/> objects built from <see cref="BodyRegion"/> flags
    /// or arbitrary Transform subtrees (useful for tails, wings, weapons, and non-humanoid rigs).
    /// </summary>
    public static class CadenceBodyMask
    {
        private static readonly Dictionary<BodyRegion, AvatarMask> regionCache = new Dictionary<BodyRegion, AvatarMask>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            regionCache.Clear();
        }

        /// <summary>
        /// Returns a cached <see cref="AvatarMask"/> matching the specified humanoid <see cref="BodyRegion"/> flags.
        /// </summary>
        public static AvatarMask GetMask(BodyRegion regions)
        {
            if (regions == BodyRegion.None || regions == BodyRegion.FullBody)
            {
                return null;
            }

            if (regionCache.TryGetValue(regions, out AvatarMask cached) && cached != null)
            {
                return cached;
            }

            var mask = new AvatarMask { name = $"CadenceMask_{regions}" };
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Root, (regions & BodyRegion.Root) != 0);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, (regions & BodyRegion.Body) != 0);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, (regions & BodyRegion.Head) != 0);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg, (regions & BodyRegion.LeftLeg) != 0);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg, (regions & BodyRegion.RightLeg) != 0);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, (regions & BodyRegion.LeftArm) != 0);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, (regions & BodyRegion.RightArm) != 0);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, (regions & BodyRegion.LeftFingers) != 0);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, (regions & BodyRegion.RightFingers) != 0);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFootIK, (regions & BodyRegion.LeftFootIK) != 0);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFootIK, (regions & BodyRegion.RightFootIK) != 0);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftHandIK, (regions & BodyRegion.LeftHandIK) != 0);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightHandIK, (regions & BodyRegion.RightHandIK) != 0);

            regionCache[regions] = mask;
            return mask;
        }

        /// <summary>
        /// Builds a transform-path <see cref="AvatarMask"/> targeting <paramref name="branchRoot"/> and its descendants.
        /// Ideal for non-humanoid rigs or isolating specific bone chains (e.g., spine, tail, weapon pivot).
        /// </summary>
        public static AvatarMask CreateSubtreeMask(Transform animatorRoot, Transform branchRoot, bool includeSelf = true)
        {
            if (animatorRoot == null || branchRoot == null)
            {
                return null;
            }

            var mask = new AvatarMask { name = $"CadenceSubtree_{branchRoot.name}" };
            // Disable all humanoid parts first so only the transform paths govern the blend.
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            }

            mask.AddTransformPath(animatorRoot, true);
            SetAllTransformsRecursive(mask, animatorRoot, animatorRoot, false);
            SetAllTransformsRecursive(mask, animatorRoot, branchRoot, true, includeSelf);
            return mask;
        }

        private static void SetAllTransformsRecursive(
            AvatarMask mask,
            Transform animatorRoot,
            Transform current,
            bool active,
            bool includeCurrent = true)
        {
            if (includeCurrent && current != animatorRoot)
            {
                string path = GetRelativePath(animatorRoot, current);
                if (!string.IsNullOrEmpty(path))
                {
                    mask.SetTransformPath(0, mask.GetTransformPath(0));
                    for (int i = 0; i < mask.transformCount; i++)
                    {
                        if (mask.GetTransformPath(i) == path)
                        {
                            mask.SetTransformActive(i, active);
                            break;
                        }
                    }
                }
            }

            for (int i = 0; i < current.childCount; i++)
            {
                SetAllTransformsRecursive(mask, animatorRoot, current.GetChild(i), active, true);
            }
        }

        private static string GetRelativePath(Transform root, Transform target)
        {
            if (target == root) return string.Empty;
            var parts = new List<string>();
            Transform current = target;
            while (current != null && current != root)
            {
                parts.Add(current.name);
                current = current.parent;
            }
            if (current != root) return string.Empty;
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
