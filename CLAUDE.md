# Triple Pick Factory (Unity)

Unity **6000.0.47f1** (Unity 6.0), URP with the Universal (3D) renderer, Linear colour space, Android target.
Everyone must open the project in this exact Unity version.

## Layout
- `Assets/Scenes/SampleScene.unity` holds the whole game UI (`TriplePickCanvas`).
- `Assets/Scripts/`: game code (`TriplePickGame`, `BoosterButton`, `TraySlot`, `OverlayPanel`, `ItemView`),
  plus two UI effects:
  - `BlurShadow`: a `Shadow` with Blur and an optional Outline.
  - `SpriteColorAdjust`: Photoshop-style Hue/Saturation/Lightness and Levels on a SpriteRenderer or a UI Image.
- `Assets/Shaders/`: `ColorAdjust.hlsl` (shared maths), `SpriteColorAdjust.shader`, `UIColorAdjust.shader`.
- `Assets/Resources/SpriteColorAdjust.mat` and `UIColorAdjust.mat` are loaded by name; keep them there.
- `Assets/Editor/TriplePickBuilder.cs`: menu **Tools > Triple Pick Factory**.

## Rules
- **Do not run "Build Scene UI" on the real scene.** It deletes `TriplePickCanvas` and rebuilds it from code,
  wiping every hand-made Inspector change (button sizes, blur shadows, colour adjust values, positions).
  To test the builder, run it in a new unsaved scene.
- Every element in the safe area is `<Name>` (empty parent: position and size only) > `<Name> Image`
  (Image, Button, effects and scripts, stretched to fill). Keep that structure for new elements.
- The `Boosters` row's HorizontalLayoutGroup is intentionally disabled (positions are manual).
- `TriplePickCanvas` must keep **Additional Shader Channels: TexCoord1 and TexCoord2** enabled;
  `SpriteColorAdjust` on UI Images needs them.
- Adding `SpriteColorAdjust` swaps the object's material to the shared colour-adjust material;
  removing the component puts the old one back.
- The top-left `SettingsButton` has no action yet (there is no settings panel).

## Working together
- Commit every `.meta` file with its asset. A missing `.meta` breaks references for everyone else.
- Only one person edits `SampleScene.unity` at a time. Say so in the team chat before you start,
  and commit and push soon after. Scene merges are hard to resolve by hand.
- Work on a branch and open a pull request. Keep commits small.
- Images, audio, fonts and models are stored with Git LFS (see `.gitattributes`); GitHub Desktop handles it.

## Merging scenes
Git uses Unity's Smart Merge for `.unity`/`.prefab`/`.asset` files once each person adds this to their
own `.git/config` (adjust the Unity install path):

```
[merge "unityyamlmerge"]
    name = Unity SmartMerge
    driver = '<Unity install>/Editor/Data/Tools/UnityYAMLMerge.exe' merge -p %O %B %A %A
    recursive = binary
```
