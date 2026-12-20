# Root Motion & Surface-Tagged Traversal

## Why Slides & Vaults Never Snap Back
`CadenceAnimator.OnAnimatorMove()` intercepts `Animator.deltaPosition` and `deltaRotation` and passes them directly to `CadenceKinematicMotor.ReceiveRootMotionDelta(...)`.

During the next update:
1. `CadenceKinematicMotor.MoveHybrid(...)` blends code-driven velocity with the animation delta according to `CurrentRootMotionWeight`.
2. The combined displacement runs through a `Physics.CapsuleCast` collide-and-slide sweep.
3. The capsule **physically moves** to the final position, stopping cleanly at walls and never snapping back when the clip ends.

## Tagging Level Geometry (`CadenceSurface`)
Drop `CadenceSurface` onto any wall, floor, ramp, or tunnel (or assign a shared `CadenceSurfaceProfile` asset created via `Assets > Create > Cadence > Surface Profile`):

| Flag | Scene Gizmo Color | Effect |
|---|---|---|
| `wallRunnable` | Cyan | Airborne + moving fast attaches horizontally along the wall plane. |
| `climbable` | Orange | Hold `Climb` (`E`) facing the wall to climb up/down/left/right and hop onto the ledge. |
| `crawlable` | Purple | Tag and gizmo only. The controller enters `Crawling` whenever you are crouched under geometry that blocks standing (any collider, tag not required yet). |
| `vaultable` | Yellow | Pressing `Jump` near the obstacle triggers automatic vaulting (uses `vaultClip` root motion or procedural arc fallback). |
| `slideSurface` | Green | Controls sliding allowed + `slideSpeedMultiplier` & `frictionMultiplier`. |

## Why Wall-Runs Don't Flicker or Fight Collision
- Forward velocity is **projected strictly onto the wall plane** (`Vector3.Cross(wallNormal, Vector3.up)`).
- Only reasonably vertical surfaces (`Mathf.Abs(normal.y) < 0.35f`) qualify as walls.
- A gentle inward stick bias keeps the capsule seated on the wall without bouncing.
- `wallRunReattachCooldown` prevents immediately re-attaching after jumping off.
