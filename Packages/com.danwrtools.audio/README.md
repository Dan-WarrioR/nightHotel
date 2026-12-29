# DanWR Tools - Audio

Audio layer shaped like FMOD. Game code only knows `IAudioService`, the data assets and `SoundHandle`; the backend behind the interface can be swapped (Unity `AudioSource` now, FMOD later) without touching callers.

Requires VContainer (`jp.hadashikick.vcontainer`) in the project manifest; UPM cannot resolve it from this package.

## Setup

The API (`DanWRTools.Audio`) lives in `Runtime`; each backend is its own assembly under `Runtime/Implementations`. The Unity backend is `DanWRTools.Audio.Implementations.Unity`; the assembly that registers it references both. Register the backend in the root lifetime scope:

```csharp
builder.RegisterEntryPoint<UnityAudioService>();
```

`RegisterEntryPoint` registers it as `IAudioService` and runs its `LateTick` and `Dispose`. The service creates a persistent `[Audio]` object that holds the pooled `AudioSource`s.

## Assets

| Asset | FMOD counterpart | Purpose |
|---|---|---|
| `SoundEvent` | Event | Clips and how to pick them, volume/pitch with random variation, bus, loop, 2D/3D settings, instance limit, cooldown, parameter curves |
| `AudioBus` | Bus | Volume group with an optional parent bus and an optional `AudioMixerGroup` for routing and effects |
| `AudioParameter` | Parameter | Named value with a range and default, set globally or per handle |

Create them from **Create > DanWR Tools > Audio**.

## Playing sounds

```csharp
audioService.Play(bellEvent, transform.position);
SoundHandle hum = audioService.Play(humEvent, transform);
hum.SetParameter(intensity, 0.5f);
hum.Stop(fadeOutSeconds: 1f);
```

- `Play(event)` is for 2D sounds, `Play(event, position)` places the sound, `Play(event, transform)` follows the transform. A looping sound stops when its followed transform is destroyed.
- `Play` returns `SoundHandle.Invalid` when the event is in cooldown, at its instance limit or has no clips. Every handle method is safe on an invalid or finished handle.
- Parameter curves on a `SoundEvent` multiply its volume and pitch by the curve value at the parameter's current value. A value set on the handle wins over the global value.
- `SetBusVolume` multiplies every sound on that bus and its child buses.

- An `AudioParameter` with a seek speed above zero moves its global value toward the set value at that many units per second; `GetGlobalParameter` returns the set value.

## Music

`MusicTrack` is a list of looping 2D `SoundEvent` layers that start together. Layers fade in and out through their own parameter curves, so one track can blend between calm and tense versions.

```csharp
MusicHandle handle = audioService.RequestMusic(track, MusicPriority.Cutscene, fadeSeconds: 2f);
handle.Release(fadeOutSeconds: 2f);
```

The request with the highest `MusicPriority` plays; among equal priorities the newest wins. When the top request changes, the old track fades out and the new one fades in over the given time. Releasing a request brings back the next one, which starts from its beginning. `MusicRequest` makes a request from a GameObject on enable and releases it on disable.

## Snapshots

`AudioSnapshot` wraps a mixer snapshot other than the mixer's start snapshot. `PushSnapshot` returns a `SnapshotHandle`; while snapshots of one mixer are pushed, the mixer blends them with equal weights, and when the last is released it returns to the start snapshot.

## Timeline

Assembly `DanWRTools.Audio.Timeline`. Put `TimelineAudio` on the `PlayableDirector` object (it needs injection) and bind both tracks to it.

- **Sound Event Track**: each clip plays its `SoundEvent` when the playhead enters it, 2D or at the clip's emitter (the bound object when the emitter is empty). With **Stop At Clip End** the sound stops, with an optional fade, when the playhead leaves the clip; use it for loops.
- **Music Track**: each clip holds a music request (default priority `Cutscene`) while the playhead is inside it and releases it on leaving, so the music under the cutscene comes back by itself.

Pausing the director keeps sounds and requests; scrubbing in Edit mode plays nothing.

## Listener

The backend owns the only `AudioListener`, on a persistent `[Audio Listener]` object, so there is always exactly one and scene loads never leave a gap. Scenes must not add their own `AudioListener`. `AudioListenerTarget` on a camera moves the listener onto that camera while it is enabled; the most recently enabled target wins, and without a target the listener stays where it was (enough for 2D menu audio). Code can do the same with `AddListenerTarget` / `RemoveListenerTarget`.

## Sound Emitter

`SoundEmitter` plays one `SoundEvent` from a GameObject without code: on enable, or through `Play` / `Stop` called from events. It needs injection (`[Inject] Construct`), so the object must be injected by a lifetime scope. A `Play` request made before injection runs once the emitter is injected.
