# Masking, Layering & NotifyState Windows

## 1. Playing Clips with `CadenceAnimator`
```csharp
var anim = GetComponent<CadenceAnimator>();
anim.Play(myClipConfig, layerIndex: 0, onEnd: () => Debug.Log("Finished!"));
```
Each `CadenceClipConfig` defines:
- `clip`: The `AnimationClip`
- `speed`, `fadeDuration`, `loop`
- `priority`: Higher `CadencePriority` prevents lower-priority clips from interrupting (`Idle < Locomotion < Traversal < Action < Dodge < Hitstun < Override`)
- `rootMotionWeight`: `0` = code-driven velocity, `1` = full root motion swept through the capsule
- `capsuleOverride`: Optionally resize the capsule height while the clip plays (e.g., slide/crawl)
- `notifyWindows`: Time-range events (`OnBegin`, `OnTick(progress)`, `OnEnd`)

## 2. Runtime Humanoid Masking (Zero `.mask` Assets)
```csharp
AvatarMask upper = CadenceBodyMask.GetMask(BodyRegion.UpperBody);
CadenceLayer upperLayer = anim.AddLayer("UpperBody", upper, isAdditive: false, initialWeight: 1f);
upperLayer.Play(reloadClipConfig);
```
Presets available on `BodyRegion`:
- `FullBody`, `UpperBody`, `LowerBody`, `Legs`, `Arms`, `LeftArmAll`, `RightArmAll`
- Combine any individual flags: `BodyRegion.RightArm | BodyRegion.Head | BodyRegion.RightFingers`

## 3. Non-Humanoid / Subtree Bone Masking
```csharp
AvatarMask tailMask = CadenceBodyMask.CreateSubtreeMask(animator.transform, tailRootBone);
anim.AddLayer("Tail", tailMask, isAdditive: false, initialWeight: 1f);
```

## 4. Additive Layers
```csharp
var flinchLayer = anim.AddLayer("AdditiveFlinch", CadenceBodyMask.GetMask(BodyRegion.UpperBody), isAdditive: true, initialWeight: 0.6f);
flinchLayer.Play(hitFlinchClip);
```

## 5. Listening to `NotifyState` Windows
```csharp
anim.OnNotifyBegin += (tag, progress) => { if (tag == "Hitbox") EnableSwordCollider(true); };
anim.OnNotifyEnd   += tag => { if (tag == "Hitbox") EnableSwordCollider(false); };
```
