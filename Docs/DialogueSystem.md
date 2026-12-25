# Dialogue system

Dialogue = graph asset. Graph = nodes. Runner walk nodes. Presenter show words in 3D. Words fly. Words fall when done.

Code lives here:

| Folder | Namespace | What inside |
|---|---|---|
| `Scripts/GameData/DialogueSystem/` | `NightHotel.GameData.DialogueSystem` | `Dialogue` (graph asset), `DialogueCharacter` (speaker), `DialogueWindowPlacement` |
| `Scripts/GameData/DialogueSystem/Nodes/` | `...DialogueSystem.Nodes` | node classes, `DialogueOutputAttribute` |
| `Scripts/Features/DialogueSystem/` | `NightHotel.Features.DialogueSystem` | runner, presenter, windows, text animator, markup, letters, choices, flags, history |
| `Scripts/Features/DialogueSystem/Clips/` | `...DialogueSystem.Clips` | Timeline track and clips |
| `Scripts/Features/DialogueSystem/Commands/` | `...DialogueSystem.Commands` | console commands |
| `Scripts/Features/DialogueSystem/Editor/` | `...DialogueSystem.Editor` | graph window, node view, localization, validator, clipboard |

Data lives here: `Data/Dialogues/` (graphs, characters), `Data/Localization/` (string table), `Prefabs/UI/Dialogue/` (window, choice, letter prefabs), `Content/UI/Dialogue*` (sprite, text material, history UI). Test room: `DevHub` scene → **Dialogues** pad (or console `room dialogues`). Room scene: `Scenes/DevRooms/DevRoom_Dialogues`.

## Big picture

1. Code call `runner.PlayAsync(dialogue, token)`. Or player press Interact on thing with `DialogueInteractable`.
2. `DialogueRunner` walk graph from Start node. One dialogue at a time. Others wait.
3. Line node → `DialoguePresenter` show window, wait, hide window. Letters fall.
4. Choice node → presenter show choice windows. Player look + press Interact. Runner go that way.
5. No next node → dialogue end. Speakers stop look at player.

## Make dialogue

1. Project window → Create → Night Hotel → Dialogue.
2. Double-click asset. Graph open. Start node already there.
3. Right-click empty space → Create → node type.
4. Drag from port to node. That is "next".
5. Port with no wire = end (or go back to choice, see below).

Graph tools:

- Ctrl+C / Ctrl+V / Ctrl+D = copy, paste, duplicate. Wires between pasted nodes stay. Text get own new table entry.
- Select nodes → right-click → **Group Selected Nodes**. Double-click group title = rename.
- Orange box on node = problem. Not connected to Start. Empty text. Empty flag. Speaker or anchor name not set up in open scene.
- Line node show "N window(s)" = how many windows this text become.

## Nodes

| Node | Do what |
|---|---|
| **Start** | Begin here. One per graph. Cannot delete. |
| **Line** | Speaker say text. Fields: Speaker, Emotion, Text, Anchor, Placement. |
| **Choice** | Player pick. One **Primary** option + up to 4 **Optional**. |
| **Set Flag** | Set flag true or false. |
| **Branch** | Flag true → True port. Else → False port. |
| **Event** | Raise HTags `GameTag` on event bus. Gameplay listen. |

### Choice rules

- Primary = continue story. Gold window.
- Optional = side talk. Blue, smaller.
- Pick optional → its branch play → branch end → back to same choice. That option gone.
- Pick primary → leave choice. Primary port empty = dialogue end (or back to outer choice).
- Choice windows follow player position, stay in front (within 30°). Player look at option, press Interact. Choice must be inside interact reach.

### Flags

- Flags live in `DialogueFlags` (Core scope). Survive scene change. Episode 2 can read Episode 1 flags.
- Not saved to disk yet. Save system not exist yet.
- Console: `flag <name> true|false` set flag. `flags` list flags.

## Text tags

Write tags in text. Can nest. Can cross window split.

| Tag | Look |
|---|---|
| `<shake>…</shake>` | letters jitter. angry, scared |
| `<wave>…</wave>` | letters bob like wave. happy |
| `<float>…</float>` | letters drift, tilt. sleepy, dreamy |
| `<glitch>…</glitch>` | letters jump, flicker. something wrong |
| `<blink>…</blink>` | letters fade in and out. important |
| `<whisper>…</whisper>` | small, keep shrink a bit |
| `<shout>…</shout>` | big, pop in hard |
| `<pause=0.6>` | stop typing 0.6 seconds |
| `<color=#F2C46D>…</color>` | color (TMP tag) |

Effect strength: `DialogueWindow` prefab → Text → `DialogueTextAnimator`.

## Long text

- Window max lines: `DialogueWindow` prefab → **Max Lines** (default 2). Width: **Max Text Width**.
- Too long → split to many windows, one after other.
- Split order: sentence end first. Sentence too long → after comma, semicolon, colon, before dash. Last resort → between words.
- Short sentences next to each other join in one window if fit.

## Speakers and anchors (scene setup)

Each level scene has `Dialogue` object. It has `DialogueRunner`, `DialoguePresenter`, `DialogueLetterPhysics`, child `ChoiceGroup`, child `DialogueHistory`.

Presenter lists:

- **Speakers**: character asset → anchor Transform, `CharacterExpressions` (face), `CharacterHeadLook` (head). Anchor = where window go. NPC: empty object above head. Kai (player): object under Main Camera, only when Dialogue object sits in same scene as camera (Lobby). No Kai entry → Kai lines use default anchor.
- **Anchors**: name → Transform. Line node **Anchor** field = this name → window go there instead of speaker.

Where window go:

1. Line has Anchor name → named anchor.
2. Else speaker anchor.
3. Else default anchor (in front of camera).

**Placement** on node:

| Placement | Do what |
|---|---|
| FollowAnchor | window follow anchor every frame |
| StayInWorld | window stay where it appear |
| FollowViewPosition | window move with player, turn only when player look too far (choices use this) |

New NPC: add `CharacterHeadLook` + `CharacterExpressions` on model (Animator object), empty anchor child above head, add row to presenter **Speakers**. Add `DialogueCharacter` asset (name, color) in `Data/Dialogues/Characters`.

Runner, presenter, history view must be in scope **Registered Components** (scene `GameplayLifetimeScope`, or room `RoomScope` in dev rooms). Main Camera must be registered too (in the gameplay scope): presenter get camera by injection, make default line and choice anchors in front of it (**Default Line Offset**, **Default Choice Offset**). Else no injection → flags, keys, windows break.

## What player see

- Window glide in from a bit above. Letters pop in one by one.
- Text color = speaker color gradient. No speaker = narrator grey.
- **Space** (gamepad South): first press finish letters, second press next line. No press = line go by itself after read time.
- Line done → letters become physics bodies. Fall, hit world, shrink, gone. Not hit each other or player (layer `DialogueLetters`).
- Wall in the way → window slide toward camera on same line, shrink same amount. Look same size on screen. Never jump sideways.
- Player walk more than 8 m from speaker → text fade, typing and read timer stop. Come back → continue.
- **H** (gamepad Select): history panel, last 12 lines. Picked options show as `» option`.
- NPC speaking → head turn to player. Behind NPC too far → look forward. Dialogue end → head back.

## Emotions

- Line node **Emotion** field = `EmotionPreset` asset from `Data/Configs/Emotions`.
- Line start → speaker face blend to emotion. Empty = keep current face.
- `Neutral` preset = face back to normal.
- Data side type is `GameData.Characters.Emotion`. `EmotionPreset` inherit it. Data cannot see Features code, so this base exist.

## Localization

- Every line text and option text = `LocalizedString`.
- Table: `Dialogues` in `Data/Localization/Tables`. Main language `uk`. `en` empty, fall back to `uk`.
- Type in node text box → write **uk** entry. First type → new key `DialogueName/nodeId`.
- Under text box: **Localization** foldout = real LocalizedString field. Pick any table, any entry, edit all languages.
- Delete node → delete only entries graph made (key start with dialogue name). Shared entries safe.
- Translate: Window → Asset Management → Localization Tables → Dialogues.
- Player build: first build Addressables (Window → Asset Management → Addressables → Groups → Build). Editor play not need this.

## Timeline

Add **Dialogue Track**, bind to scene `DialogueRunner`.

| Clip | Do what |
|---|---|
| **Dialogue Line** | show one line for clip length. For timed cutscene lines. |
| **Dialogue Play** | play whole dialogue graph. Timeline hold still until dialogue end. Choices work here. |

## Play from code

```csharp
[SerializeField, Required, FoldoutGroup("References")] private DialogueRunner dialogueRunner;
[SerializeField, Required] private Dialogue arrival;

await dialogueRunner.PlayAsync(arrival, destroyCancellationToken);
```

- `IsPlaying` = true while dialogue run. Use for barks: only play when nothing else talk.
- Cancel token → windows close, letters fall, no error.

## Add new node type

1. New class in `GameData/DialogueSystem/Nodes`. `[Serializable]`, inherit `DialogueNode`, private `[SerializeField]` fields.
2. Exit port = `string` field with `[DialogueOutput("Label")]`. List of exits = list field with `[DialogueOutput("Label", MaxCount = N)]`, element class has `[DialogueOutput]` string.
3. Handle it in `DialogueRunner.RunAsync` switch.
4. Done. Graph menu, title, ports, fields, text boxes = automatic. Optional: warnings in `DialogueValidator`.

Rename or move node class? Assets store class namespace. Add `[MovedFrom(true, "Old.Namespace")]`, reserialize dialogue assets, then remove attribute.

## Settings (where to tune)

| Thing | Where |
|---|---|
| read time, pause between lines, hearing distance | `DialoguePresenter` |
| font size, width, max lines, speaker gradient | `DialogueWindow` prefab |
| typing speed, letter pop, effect strength | `DialogueWindow` prefab → Text → `DialogueTextAnimator` |
| glide, wall check, recenter angle | `DialogueWindowMotion` (window prefab, scene `ChoiceGroup`) |
| choice colors, sizes | `DialogueChoiceWindow` prefab |
| letter count, life, fall speed | scene `DialogueLetterPhysics` |
| head turn limits, speed | `CharacterHeadLook` on NPC model |
| keys | `Data/Input/MainInputMap` → Player → AdvanceDialogue, DialogueHistory |

## Watch out

- Layers: 14 `Dialogue` (windows, choices, collide nothing), 15 `DialogueLetters`. Mirror and security cameras should skip 14 if words must not show there.
- Player interact ray must include layer 14, else cannot pick choices (set in `PlayerCharacter` prefab).
- Nunito font asset is dynamic. Play in editor → asset fill with glyphs → git show change. Clear before commit: select asset, context menu → Clear Dynamic Data. Safe.
- Choice anchor too far → outside interact reach → cannot pick.
- Unity objects: check with `if (obj)` / `if (!obj)`. Never `?.` on them.
