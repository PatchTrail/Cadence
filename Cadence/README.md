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

## What's New in v1.4
- **`CadenceWallSensor`**: Dedicated capsule-space wall sensor (separating state detection from swinging bone rays) tracking `HasLeftWall`, `HasRightWall`, `HasHeadOnWall`, `HeadOnApproachDot`, and resolved `CadenceSurface` tags — plus Scene view gizmos.
- **Headfirst Wall-Run Entry**: Approaching a `WallRunnable` wall straight on triggers `wallRunEntryClip` with a brief vertical lift and redirects smoothly left or right based on player input.
- **`CadenceTransitionAsset` (`Assets > Create > Cadence > Transition Asset`)**: Animancer-inspired reusable `ScriptableObject` transition configs playable directly via `cadenceAnim.Play(transitionAsset)`.
- **`CadenceLinearMixer`**: Clean-room 1D Playables blend mixer with damped parameter smoothing and automatic threshold sorting.

## What's New in v1.3
- **Procedural Parkour Layer (`CadenceProceduralParkour`)**: Works in `LateUpdate` on top of *any* basic Run/Jump animation (PlayableGraph-only or child `Vex_Model` rigs):
  - **Wall-Run Body Lean**: Tilts the visual model outward away from the active wall.
  - **Inside Hand-on-Wall Two-Bone IK**: Raycasts along `-wallNormal`, plants the inside palm cleanly on the wall (`palmSurfaceOffset`), aligns fingers up-and-forward, and optionally splays the proximal fingers into an open bracing hand.
  - **Outside Arm Counter-Balance**: Spreads the free arm outward during wall-runs.
  - **Landing Pelvis Squash & Recovery**: Dips the hips proportional to vertical impact speed and springs smoothly back up.

## What's New in v1.2
- **Zero-Dependency 3rd-Person Orbit Camera (`CadenceOrbitCamera`)**: Reads `LookInput`, dynamically lowers for crouch/crawl/slide, pushes shoulder away from active walls, adds speed FOV kick + Dutch roll + landing thud, and uses asymmetric fast-in/slow-out sphere-cast collision.
- **Optional Cinemachine 3.x Bridge (`CadenceCinemachineBridge`)**: Lives in its own `Cadence.Cinemachine` asmdef using `versionDefines` (`CADENCE_HAS_CINEMACHINE`) — zero errors without Cinemachine, auto-enables when `com.unity.cinemachine` 3.0+ is installed.

## What's New in v1.1
- **Child-`Animator` Bridge (`CadenceAnimatorBridge`)**: Supports `Vex_Player` &rarr; child `Vex_Model` hierarchies automatically with zero manual wiring.
- **Two-Bone `LateUpdate` Foot IK**: Analytic law-of-cosines solver that works on PlayableGraph-only Animators (no Animator Controller required!), preserves animated foot lift, and aligns feet against walls on wall-runs.
- **Automatic Vaulting**: Double forward probe (waist hit + chest clearance) against `Vaultable` obstacles; uses `vaultClip` root motion or a procedural arc fallback.
- **Contextual Targets (`CadenceTarget`)**: Tag enemies, interactables, ladders, ziplines, bounce pads, and props; controller exposes `CurrentTarget`, `TargetDistance`, and `TargetDirection`.
- **`PlayMasked()` One-Liner**: Auto-creates/reuses a named `BodyRegion`-masked layer, fades in, plays the clip, and fades the layer back to `0` on completion.
- **Lean & Tilt Signals**: Exposes smoothed `WallLeanAngle` and `SlideTilt` for camera rigs and character tilt.

## Known Limitations
- `Crawlable` tag is gizmo/metadata only; crawling triggers under any collider blocking standing headroom.
- Root motion deltas received in `OnAnimatorMove` are consumed on the next frame's `Update` sweep.
