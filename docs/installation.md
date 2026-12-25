# Installation

## Requirements

- Godot 4.8 or later, .NET version.
- .NET SDK 10.0 or later.
- A C# solution, even for a game written in [GDScript](gdscript.md), since the plugin is C#. Step 2 creates it.

## From the Asset Store

1. Install **Forge Gameplay System** from the Godot Asset Store, via the **Asset Store** tab in the Godot editor.

   When choosing which files to import, keep `Directory.Build.props` selected. MSBuild imports it automatically, and it is what wires Forge into your build without any edit to your `.csproj`. The `forge_samples` folder is optional; see [Sample Project](#sample-project).

2. If your project has no C# solution yet, create one via `Project > Tools > C# > Create C# solution`.

3. Build your project by clicking `Build` in the top-right corner of the editor.

4. Enable **Forge Gameplay System** under `Project > Project Settings > Plugins`.

> **Already have a `Directory.Build.props`?** Don't let Forge's copy replace it. Skip that file when importing, and add this line to your own instead:
> ```xml
> <Import Project="addons/forge/Forge.props" />
> ```

## Manual installation

Download the `.zip` attached to the [latest release](https://github.com/gamesmiths-guild/forge-godot/releases/latest) and extract it into your project root. It contains exactly the same files as the Asset Store package.

Alternatively, copy the `addons/forge` folder and `Directory.Build.props` from this repository into your project. If you'd rather not add `Directory.Build.props`, add this line to your `.csproj` before the closing `</Project>` tag instead:

```xml
<Import Project="addons/forge/Forge.props" />
```

Then follow steps 2–4 above.

## Updating from 0.5.0

**Start with the attribute values saved in your scenes, before you install anything.** Versions 0.3.0 to 0.5.0 saved the values set on a `ForgeAttributeSet` node in a form the new version can't read. If you skip this, the attributes go back to their class's values, and saving the scene drops yours.

1. Close Godot, and commit or back up your project.

2. With your code editor's find in files, look for this in every `.tscn` file that mentions `AttributeValues.cs`:

   ```text
   Object(RefCounted,
   ```

   and replace it with:

   ```text
   Object(Resource,
   ```

3. Open the project in Godot 4.8, which moves your `.csproj` to .NET 10.

4. Install the new version over the old one. Nothing has to be deleted.

5. Click `Build` in the top-right corner of the editor.

In your C# code:

- `PreEffectExecute` and `PostEffectExecute` on an `AttributeSet` take an `EffectEvaluatedData`, and they run now. In 0.5.0 nothing called them.
- A class of your own that implements `IForgeEntity` has more to call each physics step and frame. See [In Godot](statescript/README.md#in-godot).
- `CueParameters` has a `Position` and a `Normal` before `CustomParameters`.
- `Tag` and `TagContainer` serialize with a `BitWriter` and a `BitReader` instead of byte arrays.
- An entity's effects advance in the physics step instead of every frame, and cues play at the end of the frame.

In your abilities:

- An ability whose `TriggerSource` is `TagAdded` starts once, when its tag appears. It used to start again at any other tag change while the tag was still there.

In your Statescript graphs:

- `Apply Effect` and `Effect` work out their [Context Data](statescript/resolvers/effect-context-data-resolver.md) for each target. A random roll inside it used to be shared by all of them and is now one roll each. To share it again, store the roll in a variable first.

## Sample Project

The `forge_samples` folder contains the Quick Start's finished scene plus 2D and 3D demos of attributes, effects, abilities, cues, Statescript, GDScript, rewind and networking in a running game. It is optional — skip it during import if you don't want sample code compiled into your project, along with the two sample attribute sets in `forge_generated/attribute_sets/` (`HeroAttributes` and `MovementAttributes`), which the plugin generated from the samples' definitions.

The samples declare their own gameplay tags in `forge_samples/forge_samples_tags.tres`. To run them, open the **Tags** dock and click **Find Sources**, which will offer to add it. Then open `forge_samples/Main.tscn` and run it to pick a demo from the hub.

## Local Core Development (Optional)

When developing `forge-godot` together with the core `forge` repository, `Forge.props` automatically switches to local project references when both repositories are cloned as sibling folders:

```text
Projects/
├── forge/
└── forge-godot/
```

This allows direct source-level development across both repositories without requiring local NuGet packages.

## Next

Follow the [Quick Start](quick-start.md) to build your first Forge scene.
