# Controls, Foot IK & Editor Tools

## 1. Controls & Keybindings (`CadenceInputReader`)
Works out of the box with Unity Input System 6.7:
- **Move**: `WASD` / Arrow keys
- **Look**: Mouse delta
- **Jump / Wall-Jump**: `Space`
- **Sprint**: `Left Shift`
- **Crouch / Slide (while sprinting)**: `C` or `Left Ctrl`
- **Climb**: Hold `E`

To use your own rebindable `InputActionAsset`, assign it to `customActions` with actions named: `Move`, `Look`, `Jump`, `Sprint`, `Crouch`, `Climb`.

## 2. Sticky Feet (`CadenceFootIK`)
- Automatically casts rays downward on slopes/stairs (`SetSurfaceMode(Vector3.down, 1f)`).
- During wall-runs, `CadenceCharacterController` automatically aims Foot IK toward `-activeWallNormal` so feet plant on the wall!
- Adjust `footHeightOffset` to match your character's sole thickness, and `maxPelvisDrop` for stairs.
- **Requires `OnAnimatorIK`**, which Unity only calls for Animator Controller layers with *IK Pass* enabled. If it never fires (e.g. a PlayableGraph-only Animator), `CadenceFootIK` logs a warning after 120 frames and stays inactive.

## 3. Clip Trimmer & Retimer (`Tools > Cadence > Clip Trimmer & Retimer`)
Trim start/end seconds, adjust playback speed, toggle looping, and export a fresh `.anim` asset directly inside Unity.

## 4. Live Debugger & Playground (`Tools > Cadence > Setup & Live Debugger`)
- **Generate Greybox Traversal Playground**: One-click test course with every surface type.
- **Live Play Mode Debugger**: Shows `MoveState`, grounded flag, speed, capsule height, blended root motion weight, and every active Playables layer with clip name, normalized progress, and priority.

## 5. Plugging in Motion Matching Later
`CadenceCharacterController` implements `ICadenceLocomotionSource` (`WorldVelocity`, `DesiredMoveDirection`, `FacingDirection`, `MoveState`, `IsGrounded`). A future v1.1 module (or open-source matcher like `MxM` / `JLPM22/MotionMatching`) can read this interface without touching the kinematic motor or surface tags.
