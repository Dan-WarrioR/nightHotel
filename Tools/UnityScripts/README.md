# Unity editor scripts

One-off scripts that regenerate committed assets. They live outside `Assets`, so the Editor never compiles them or adds menus. Run one against the open Editor, outside Play mode:

```
unity command script eval --file Tools/UnityScripts/<script>.cs --project-path "E:\Programming\Repos\nightHotel"
```

- `bake_cup_hand_clips.cs` bakes the right-arm clips `PlayerCupHold*` and `PlayerCupDrink*` for camera pitches -60, -30, 0 and 30, and rebuilds the `LookPitch` blend trees of the `HeldItem` layer in `PlayerFirstPerson.controller`. The cup poses relative to the eyes and the sip timing are the constants at the top. The finger grip is not baked: it is `PlayerCupGrip.anim`, edited by hand.
- `build_administrator_avatar.cs` rebuilds `HotelAdministrator_Avatar.asset` from `HotelAdministrator_final.vrm` with wider finger curl limits (fingers 90/100/80 degrees, thumb 30/60/60). UniVRM always builds its avatar with Unity's default limits; the player prefab uses this avatar instead. Run it again after reimporting the VRM with a changed skeleton.
