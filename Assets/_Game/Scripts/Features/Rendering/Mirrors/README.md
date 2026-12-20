# Mirrors

Mirror show world. Mirror expensive. Read before touch.

## Pieces

- `PlanarMirror` - on mirror. Know own glass, corners, reflection matrix. Get injected, tell boss "me here".
- `MirrorRenderer` - boss. Live in `CoreLifetimeScope` prefab with own camera. Every frame: find viewer, pick mirrors, render, hand out textures.
- `ViewerCameraFinder` - find main screen camera.
- `MirrorSelector` - pick mirrors: face viewer, close, in view, not behind wall. Biggest on screen first. Max N.
- `ReflectionCamera` - put camera behind glass, flip, cut at glass, render.
- `ReflectionTextures` - make temp textures, size by screen size of mirror. Free next frame.
- `MirrorCandidate` - mirror + how much screen it take.

## Use

1. Drop `Prefabs/Props/Mirror.prefab` in scene.
2. Put it under object listed in scene scope "Auto Inject Game Objects". No inject = dark glass.
3. Blue arrow (forward) = side that reflect.

## Layers

- `MirrorOnly` - only mirrors see it. Ghost live here.
- Mirror hide `VRMFirstPersonOnly`, show full body with head.
- `Reflected Layers` on mirror pick what it show.

## Cost

- Each rendered mirror = whole scene again, shadows too.
- Budget, resolution, blocker layers: on `MirrorRenderer`.
- Reflection use `Data/Settings/Mirror_Renderer` (no SSAO, decals, outline).
- Only colliders on "Occluder Layers" block mirror. Wall without collider no block.
- No mirror in mirror. Other mirror show dark glass.
