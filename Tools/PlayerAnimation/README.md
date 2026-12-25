# Player animation pipeline

Blender 5.3 scripts that generate the player clips in `Assets/_Game/Content/Characters/Player/Animations`. The folder is outside `Assets`, so Unity never imports or builds it.

Run from this folder:

```
blender -b animations/Player_Character.blend --python scripts/build_library.py
blender -b animations/Player_Character.blend --python scripts/build_crouch_clips.py
blender -b animations/Player_Character.blend --python scripts/export_rig.py -- animations/fbx/Player_Rig.fbx
blender -b animations/characters/Mira.blend --python scripts/build_npc_clips.py -- Mira
blender -b animations/characters/Yuki.blend --python scripts/build_npc_clips.py -- Yuki
```

- `build_library.py` builds and checks every clip, then writes `animations/fbx/*.fbx`. It stops when a check fails.
- `build_crouch_clips.py` builds, checks and exports the crouched idle and the four crouched walks at the in-game crouch speeds.
- `build_reference_idle.py` recomputes the crossed-arms contact. Delete `animations/data/arms_crossed_pose.json` first after changing the character.
- `build_npc_clips.py` builds and checks the clips of one story character: idles, gestures and walk. Solved arm poses are cached in `animations/data/arms_<Name>_<group>.json`; delete the file after changing the character or a placement.
- `prepare_character.py` applies the cuff, wrist, hand and shoulder corrections to an imported original VRM, and removes the arm skin hidden under the sleeves (`covered_skin.py`).
- `export_character.py` writes `Assets/_Game/Content/Characters/Administrator/HotelAdministrator_final.vrm` from `Player_Character.blend` with the VRM Add-on for Blender, after removing covered skin if the blend still has it: `blender -b animations/Player_Character.blend --python scripts/export_character.py`.
- `preview_export.py` and `preview_render.py` draw preview videos on the CPU (`numba`, `opencv-python-headless`, `imageio-ffmpeg`).

In Unity every clip is Humanoid with the avatar copied from the `<Name>_Rig.fbx` of its character, and its root rotation and position are baked into the pose.

## Motion sources

- 100STYLE dataset by Ian Mason, Sebastian Starke and Taku Komura, CC BY 4.0, doi:10.1145/3522618. Walks. Attribution is required in the game credits.
- CMU Graphics Lab Motion Capture Database, subject 09, BVH conversion by cgspeed. Run and jog.
