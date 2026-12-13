# IK system

Hands and feet are driven by **poses authored in the editor**. Gameplay code only plays a pose; it never computes hand positions itself. New behaviour is added by writing a new modifier class, not by editing the solver.

Code: `Assets/_Game/Scripts/Features/Characters/IK` (namespace `NightHotel.Features.Characters.IK`).

| Folder | Contents |
|---|---|
| `IK/` | `CharacterIK` (per-character solver component), `IKPoseHandle`, `IKPriority`, `HandAttachment` |
| `IK/Poses/` | `IKPose` (component you author), `IKPoseEntry`, `IKGizmos` |
| `IK/Data/` | `IKGoal`, `IKGoalContext`, `IKBlendSettings`, `IKTarget` |
| `IK/Modifiers/` | `IKGoalModifier` base class and the built-in modifiers |
| `IK/Solver/` | `IKLimbSolver` (two-bone IK + fingers), `LimbFrame` (bone lookup) |

Related: `GameData/IK/HandPose` (finger pose asset), `ProjectTools/IK` (editor preview), `Interaction/PoseInteractable`.

## How a frame works

1. Something calls `character.IK.TryPlay(pose, priority, out handle)` and blends the handle in.
2. Every `LateUpdate`, `CharacterIK` asks the handle for each limb's goal: the entry's target, then every modifier in order.
3. `IKLimbSolver` bends the arm or leg toward the goal (elbow/knee toward the hint), rotates the hand or foot, and curls the fingers.

## Authoring a pose

Add an `IKPose` component to the object:

- **Stand Point**: where the character's feet are. Used by the editor preview.
- **Blend In / Blend Out**: duration and ease.
- **Entries**, one per limb:
  - **Limb**: `LeftHand`, `RightHand`, `LeftFoot`, `RightFoot`.
  - **Target**: a Transform. Hands: position = palm centre, blue axis = fingers, green axis = back of the hand. Feet: position = ankle, blue = toes, green = top of the foot.
  - **Hint** (optional): where the elbow or knee should point. Empty = the default from `CharacterIK`.
  - **Hand Pose** (optional): a `HandPose` asset.
  - **Wrap Surface** (optional): a collider the fingers wrap around.
  - **Modifiers**: calculations applied to the goal, in order (pick from the dropdown).

The simplest interaction needs no code: add `IKPose` + `PoseInteractable` + a collider. Interacting blends the pose in, holds it for `Hold Duration`, and blends it out.

## Fingers

A `HandPose` asset (`Create > Night Hotel > IK > Hand Pose`) stores the curl angle of every joint of every finger. Assets live in `Data/Configs/HandPoses`: `OpenPalm`, `Grip`, `Fist`, `Point`.

The curl is scaled by the handle's `Grip` (0..1). With a **Wrap Surface**, the hand pose angles become the maximum: each finger curls joint by joint and stops when it touches the collider. One `Fist` therefore fits a thin handle and a thick railing.

Examples:
- Flat palm on a door: target on the door surface, `OpenPalm`, no wrap surface.
- Holding a handle or cylinder: target beside the handle, `Fist`, wrap surface = the handle's collider.

## Using it from code

```csharp
if (!interactor.IK.TryPlay(pose, IKPriority.Interaction, out var handle))
{
    return false;
}

try
{
    await UniTask.WhenAll(handle.BlendInAsync(token), handle.GripAsync(1f, pose.BlendIn, token));
    // ... the interaction ...
    await UniTask.WhenAll(handle.BlendOutAsync(token), handle.GripAsync(0f, pose.BlendOut, token));
}
finally
{
    handle.Release();
}
```

`IKPoseHandle`:
- `BlendInAsync`, `BlendOutAsync`, `BlendAsync(weight, settings)`: animate the weight.
- `GripAsync(grip, settings)`: animate the finger pose.
- `SetWeight(weight, grip)`: set both immediately (used by Timeline).
- `SetTarget(entryIndex, target)`: replace an entry's target at runtime (procedural drivers).
- `Pin()`: freeze targets relative to the character (used when the held object becomes a child of the hand).
- `Release()`: always call it in `finally`. Safe to call twice.
- `Token`: cancelled when the handle is released.

**Priority**: a higher `IKPriority` takes the limbs over from a lower one (`Cutscene` beats `Interaction`). The old handle is released and its `Token` is cancelled, so its async flow stops. Equal or lower priority fails `TryPlay`.

`HandAttachment.AttachAsync` moves an object into the hand and parents it to the hand bone (see `PickableItem`).

## Timeline

Add an `IKTrack` bound to the character's `CharacterIK` (`Cutscene` binds it automatically) and `IKClip`s that reference an `IKPose`. The clip weight drives the pose weight and grip, at `Cutscene` priority.

## Adding a calculation

Derive from `IKGoalModifier`. It appears in the modifier dropdown of every pose entry.

```csharp
[Serializable]
public sealed class MyModifier : IKGoalModifier
{
    [SerializeField] private float amount = 0.1f;

    public override void Apply(in IKGoalContext context, ref IKGoal goal)
    {
        goal.Position += context.Frame.CharacterRoot.up * amount;
    }
}
```

`IKGoal` holds `Position`, `Rotation`, `Hint`, `Weight`, `RotationWeight`, `Grip`. `IKGoalContext` gives the limb's `Frame` (bones, character root) and the `Pose`.

Built-in modifiers:
- `ArcLift`: lifts the hand along an arc while it travels (reaching for an item).
- `RotationLead`: the hand rotation arrives before the position.

Keep modifier classes in the `Modifiers` namespace: `[SerializeReference]` data stores the namespace, so moving or renaming a modifier breaks saved poses.

## Editor preview

Select a pose, or any of its children or targets, to see a transparent character at its Stand Point with the pose applied. The preview runs the same evaluation and solver code as the game. The character prefab is set in `Project Settings > Night Hotel > IK Preview` (stored in `ProjectSettings/IKPreviewSettings.asset`). It needs `CharacterIK` on a Humanoid `Animator`.

## Test area

`DevRoom` has `IKTestPolygon` (x = 7..14): a button press (`Point`), a two-hand railing grip (`Fist` + wrap), a foot on a step, flat palms on a counter with elbow hints, and a vertical handle (`Fist` + wrap). Stand on a station's Stand Point facing the prop and interact.

## Limitations

- Fingers only curl; there is no finger spread and no thumb opposition control.
- Wrap uses a fingertip estimated at 0.8 of the intermediate phalanx.
- Four limbs only. Look-at is still Mecanim in `CharacterAnimator`; there is no spine or hips IK.
- The preview uses a muscle-zero rest pose for limbs the pose does not drive.
