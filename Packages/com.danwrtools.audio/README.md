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

## Sound Emitter

`SoundEmitter` plays one `SoundEvent` from a GameObject without code: on enable, or through `Play` / `Stop` called from events. It needs injection (`[Inject] Construct`), so the object must be injected by a lifetime scope. A `Play` request made before injection runs once the emitter is injected.
