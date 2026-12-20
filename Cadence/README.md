# Cadence (Unity 6.7)

A clean-room **Playables animation, masking, zero snap-back root motion, surface-tagged traversal, and Foot IK** toolkit built for **Unity 6.7 (`6000.7.0f1`)** and **Unity Input System 6.7**.

## What Cadence Solves
- **No Animator Controller spaghetti**: Play clips directly from C# or Inspector `CadenceClipConfig` slots with crossfades, priorities, `OnEnd` callbacks, and `NotifyState` time windows.
- **Effortless Animation Masking**: Generate and cache `AvatarMask` objects at runtime via `BodyRegion` `[Flags]` (`UpperBody`, `LowerBody`, `RightArmAll`, etc.) or arbitrary bone subtrees.
- **Zero Snap-Back Root Motion**: `CadenceAnimator` intercepts `OnAnimatorMove()` deltas and funnels them directly through `CadenceKinematicMotor`'s collide-and-slide capsule sweep — slides, dodges, vaults, and climbs physically move the capsule and never yank back.
- **Reliable Wall-Running & Traversal**: `CadenceSurface` / `CadenceSurfaceProfile` tags walls as `WallRunnable`, `Climbable`, `Crawlable`, `Vaultable`, or `SlideSurface`. Wall-running projects movement onto the wall plane with cooldown hysteresis so you never bounce or flicker.
- **Sticky Feet (Foot IK)**: `CadenceFootIK` probes downward on slopes/stairs and toward `-wallNormal` during wall-runs.
- **Easy Controls & Rebinding**: `CadenceInputReader` works immediately with Unity Input System defaults (`WASD`, `Space`, `Shift`, `C/Ctrl`, `E`) or accepts a custom `InputActionAsset`.
- **Motion-Matching Ready**: `ICadenceLocomotionSource` exposes velocity, facing, desired direction, grounded state, and `MoveState` for plugging in future matchers (such as MxM or `JLPM22/MotionMatching`).

## Quick Start
1. Import `Cadence/` into `Assets/` (or import `Cadence.unitypackage`).
2. Open **`Tools > Cadence > Setup & Live Debugger`**.
3. Click **Generate Greybox Traversal Playground** to spawn a ready test course.
4. Select your character GameObject (with a Humanoid rig) and click **Attach Full Cadence Rig**.
5. Drag your animation clips into `CadenceCharacterController`'s clip slots (set `slideClip.rootMotionWeight = 1` for root-motion slides!).
6. Press **Play** and watch live layer weights, root motion ratio, and capsule height inside **Cadence Studio**.

## Documentation
- [Masking & Layering Guide](Docs/01_Masking_And_Layering.md)
- [Root Motion & Traversal Guide](Docs/02_RootMotion_And_Traversal.md)
- [Controls, Foot IK & Tools Guide](Docs/03_Controls_FootIK_And_Tools.md)

## Known Limitations
- **Vaulting is not implemented.** `Vaultable` surfaces are tag/gizmo only; `CadenceMoveState.Vaulting` is never entered.
- **Crawling** is entered when crouched under blocked headroom; the `Crawlable` tag is not read yet.
- **Foot IK** needs `OnAnimatorIK` callbacks (Animator Controller with *IK Pass*); see the Foot IK guide.
- No camera rig is included; `CadenceInputReader.LookInput` is exposed but unused.
