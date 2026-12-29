# Forge for Godot Documentation

This documentation covers the integration of the Forge Gameplay System into the Godot Engine through the Forge for Godot plugin.

## What is Forge?

Forge is an engine-agnostic gameplay framework that provides a robust foundation for building complex and maintainable game systems in C#. It is inspired by Unreal Engine's Gameplay Ability System (GAS), offering a structured approach to key gameplay features such as attributes, effects, abilities, events, tagging, cues, and state-based ability scripting through Statescript.

For detailed documentation on the core framework concepts, see the [main Forge documentation](https://github.com/gamesmiths-guild/forge/blob/main/docs/README.md).

![The Godot editor with a Forge scene, an effect in the Inspector and a Statescript graph in the bottom panel](images/quick-start/editor-overview.png)

## Architecture

Forge for Godot connects the Forge system to Godot's node architecture through:

### Core Management

- **ForgeBootstrap**: Autoload singleton initializing and maintaining Forge managers.
- **TagsManager**: Central registry for gameplay tags (hierarchical).
- **CuesManager**: Routing and management for all audio/visual feedback handlers.

### Integration Components

- **Custom Nodes**: Godot nodes that implement or integrate Forge features.
- **Networking**: A [`ForgeNetworkSession`](nodes.md#forgenetworksession) hosts or joins a session over ENet, with the server in charge, and replicates every networked `ForgeEntity` to the clients. See [Networking](networking.md).
- **Custom Resources**: Godot resources for configuring Forge elements in the Inspector.
- **Editor Extensions**: UI tools to manage tags, Statescript graphs, and Forge data (e.g., the Tags Editor, Statescript Graph Editor).

### Data Flow

1. **Configuration**: Define attribute sets, effects, tags, abilities, events, and cues via code and resources.
2. **Runtime Initialization**: ForgeBootstrap loads and configures all managers.
3. **Entity Integration**: Use ForgeEntity nodes or implement IForgeEntity on custom nodes.
4. **Gameplay Logic**: Effects and abilities are applied, managed, and resolved system-wide.
5. **Feedback**: Cues trigger visual/audio output based on game events and state changes.

## Core Systems Overview

### Tags System

A hierarchical classification system for entities, effects, and abilities. Tags use dot notation and inheritance for flexible matching (e.g., `"ability.damage.fire"`).

Tags are stored in tag source resources and managed from the **Tags** dock in the Godot editor. See [Gameplay Tags](gameplay-tags.md).

### Attributes System

Attributes represent numeric values that can be modified by effects:

- Integer values with configurable min/max ranges — see [Attribute Values Are Integers](https://github.com/gamesmiths-guild/forge/blob/main/docs/attributes.md#attribute-values-are-integers) for why, and for the scaled-integer convention for fractional stats.
- Flat, percentage, and override modifier operations, layered across calculation channels.
- Support for modifiers that derive their values from other attributes.
- Custom attribute sets for grouping related attributes, written as C# classes or described in the inspector with no code — see [Attribute Set Definitions](attribute-set-definitions.md).

### Effects System

Effects are the primary way to modify entity attributes and tags:

- Attribute modifications through various operations and formulas.
- Duration control (instant, timed, infinite).
- Periodic execution for damage-over-time style effects.
- Sophisticated stacking rules for multiple effect instances.
- Custom calculations and execution logic.
- Change notifications a buff bar can subscribe to — see [Observing an Entity from a Godot Node](nodes.md#observing-an-entity-from-a-godot-node).

### Abilities System

Defines, grants, and activates gameplay powers or actions:

- Supports cooldowns, resource costs, activation requirements, instancing policies, and custom behaviors.
- Can be granted via effects or directly to entities.
- Triggers automatically from events or tags, or manually from code.
- Activates from the player's input actions, collected once per physics step by a [`ForgeInputCollector`](nodes.md#forgeinputcollector).
- Change notifications an ability bar can subscribe to — see [Observing an Entity from a Godot Node](nodes.md#observing-an-entity-from-a-godot-node).

### Shots

Hitscans, lightweight projectiles and blasts, fired from graphs or code and tested on the server as the shooter saw them, with penetration, hitboxes and knockback. See [Shots](shots.md).

### Events System

A flexible event bus for passing tagged event data across entities:

- Used to trigger abilities, propagate gameplay reactions, and decouple systems.
- Subscribe and react to events based on tag and optional payload data.

### Cues System

Cues connect the gameplay simulation layer with the presentation layer, translating gameplay events into visual and audio feedback:

- Triggers audio/visual feedback in response to gameplay events and effect changes.
- Organizes cues and handlers using tags for flexible assignment.
- Passes custom parameters for feedback intensity, color, sound, and more.
- Ships a [handler library](nodes.md#cue-handler-library) for particles, spawned scenes, audio, animation, camera shake and hit stop, so the common hookups need no C#.

### Statescript System

Statescript is a state-based scripting system for defining ability behaviors:

- **Node Graph**: Graphs composed of Entry, Exit, Action, Condition, and State nodes define execution flow.
- **Hybrid Execution**: Combines declarative state management with imperative message propagation.
- **Subgraphs**: State nodes own downstream subgraphs, providing automatic lifetime management and cleanup.
- **Variables**: Mutable graph variables and entity-level shared variables connect graph logic to runtime data.
- **Property Resolvers**: Data-driven inputs from attributes, tags, comparisons, and activation context.
- **Engine Access**: Godot-only nodes and resolvers for the scene tree, transforms, physics queries, animation and more.
- **Ability Integration**: Graphs plug directly into the Abilities system as `IAbilityBehavior` implementations.
- **Visual Editor**: Built-in Statescript graph editor integrated into the Godot editor for visual authoring.

## Using Forge in Godot

### Plugin Initialization

When enabled, the plugin:

1. Registers the ForgeBootstrap autoload.
2. Adds the **Tags** dock and the **Statescript** panel to the editor.
3. Loads and persists tag data.

### Entity Creation

Forge-enabled entities can be created by:

1. Adding a ForgeEntity node as a child, or
2. Implementing IForgeEntity on your custom node class.

### Rewinding a Level

A [`ForgeWorldHistory`](nodes.md#forgeworldhistory) keeps the last few seconds of every entity in a level, so the game can pause and roll the whole level back, with the entities that died or spawned meanwhile. The Rewind sample in `forge_samples/demos/04_rewind/` shows it.

### Effect and Ability Application

Apply effects and activate abilities via:

- Direct API calls on the EffectsManager and Abilities manager.
- Dedicated scene nodes (e.g., EffectArea2D) for area/raycast interactions.
- The EffectApplier helper for flexible, reusable logic.

## Debugging

The Forge NuGet package includes [Source Link](https://learn.microsoft.com/en-us/dotnet/standard/library-guidance/sourcelink) support and publishes a symbol package (`.snupkg`) to the [NuGet symbol server](https://learn.microsoft.com/en-us/nuget/create-packages/symbol-packages-snupkg#nugetorg-symbol-server). This allows you to step into Forge's source code during debugging, just as if it were part of your own project.

To enable this, configure your IDE/debugger to:

1. **Enable Source Link support** so the debugger can download source files from GitHub.
2. **Disable "Just My Code"** (or equivalent) so the debugger allows stepping into external library code.
3. **Enable the NuGet.org symbol server** (`https://symbols.nuget.org/download/symbols`) so the debugger can download the necessary debug symbols.

Refer to your IDE's documentation for the specific settings locations. Most modern .NET IDEs and debuggers (Visual Studio, Visual Studio Code, Rider, etc.) support Source Link and NuGet symbol servers.

## Next Steps

- [Installation](installation.md): Requirements, Asset Store and manual installs, and the samples.
- [Quick Start Guide](quick-start.md): Build a character, a burning campfire and a Statescript heal in about fifteen minutes.
- [Gameplay Tags](gameplay-tags.md): Organize tags across sources, use the Tags dock, and repair broken references.
- [Attribute Set Definitions](attribute-set-definitions.md): Define attribute sets in the inspector, and use them as they are or through a generated C# class.
- [GDScript](gdscript.md): Use Forge from GDScript, and write ability behaviors, custom executions and calculators, effect components and cue handlers in it.
- [Forge Nodes Documentation](nodes.md): Learn about the Forge nodes provided by the plugin.
- [Resources Documentation](resources.md): Explore all configurable resource types—effects, abilities, tags, cues, and more.
- [Networking](networking.md): Host or join a session, networked entities and what a client sees, effects and graphs on a client, regions, the asset manifest, dedicated servers, the conditioner and the network overlay.
- [Shots](shots.md): Hitscans, lightweight projectiles and blasts, with penetration, hitboxes and knockback.
- [Statescript Documentation](statescript/README.md): Learn how to build ability behaviors visually with Statescript graphs.
- [Designing Graphs](statescript/designing-graphs.md): How to think in Statescript, with graphs from the samples and the usual mistakes.
- [Helper Classes](helper-classes.md): Find utility classes to streamline effect application, manager access, and integration patterns.
- For gameplay programming API and advanced usage, see the [core Forge documentation](https://github.com/gamesmiths-guild/forge/blob/main/docs/README.md).
