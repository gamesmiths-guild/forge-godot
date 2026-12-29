# Forge for Godot

[![CI](https://github.com/gamesmiths-guild/forge-godot/actions/workflows/validate-project.yml/badge.svg)](https://github.com/gamesmiths-guild/forge-godot/actions/workflows/validate-project.yml)
[![Godot .NET](https://img.shields.io/badge/Godot-4.8%2B%20.NET-478cbf)](https://godotengine.org/download/)
[![License](https://img.shields.io/badge/license-MIT-green)](LICENSE)

**A gameplay framework for Godot, bringing Unreal’s Gameplay Ability System concepts to Godot.** Attributes, effects, abilities, gameplay tags, events and cues, configured in the Inspector, scripted in Statescript graphs, GDScript or C#, and played online with server-authoritative networking and client prediction.

https://github.com/user-attachments/assets/65aab8e0-625d-4f53-bc1c-1dee442e5735

Forge for Godot brings the engine-agnostic [Forge Gameplay System](https://github.com/gamesmiths-guild/forge) into Godot as nodes, resources and editor tools. A burning floor, a dash with a cooldown, a shield that drains mana, an enemy that chases and attacks: you build these from data and graphs, so they stay readable as your game grows, and the same abilities play over the network.

## What it looks like

### Abilities as graphs

Statescript is a visual, state-based scripting system for ability behavior. This is the shield from the samples: commit the mana cost, apply damage reduction, show the bubble, pay again on every hit, and drop when mana runs low or the key is pressed again. No code.

![A Statescript graph for a toggled shield](docs/images/statescript/shield-graph.png)

Built-in nodes reach the scene, physics, navigation, input, animation and audio, so a dash, a projectile or a spawner can be authored rather than coded. See [Statescript](docs/statescript/README.md).

The dash, running next to its graph:

https://github.com/user-attachments/assets/7ee8bfe0-ae47-42ea-8988-a500ff96c49b

### Abilities in GDScript

Ability behaviors, custom executions and calculators, effect components, attribute set hooks and cue handlers can all be written in GDScript. This is an enemy's attack from the samples:

```gdscript
extends ForgeAbilityScript
## Damages the ability's target, once per cooldown.

@export var damage_effect: ForgeEffectData


func _on_started(context: ForgeAbilityContext) -> void:
	if context.CommitCooldown():
		context.ApplyEffect(damage_effect, context.Target)
	context.End()
```

The rest of Forge is open to GDScript through the `ForgeEntity` node. See [GDScript](docs/gdscript.md).

### Gameplay data in the Inspector

Effects, abilities, cues and attribute sets are resources. A damage-over-time effect is a few fields: a modifier, a duration, a period.

<p>
<img src="docs/images/quick-start/burning-effect.png" alt="A periodic Burning effect in the Inspector" width="380">
<img src="docs/images/quick-start/attribute-set-definition.png" alt="An attribute set defined in the Inspector" width="380">
</p>

Attribute sets can be written in C# or described in the Inspector with no code. See [Attribute Set Definitions](docs/attribute-set-definitions.md).

### Nodes that fit Godot

Add a `ForgeEntity` to any node to give it attributes, tags, effects and abilities. `EffectArea2D/3D`, `EffectRayCast2D/3D`, `EffectShapeCast2D/3D` and `ForgeProjectile2D/3D` apply effects through physics. Ready-made cue handlers play particles, sounds, animations, camera shake and hit stop when an effect says so.

![The Quick Start scene in the editor](docs/images/quick-start/editor-overview.png)

### Multiplayer built in

Add a `ForgeNetworkSession` to the level and turn on `Networked` on its entities. The server simulates everything from the players' input and replicates attributes, tags, effects, cues, graphs and bodies to every client over ENet. Each client predicts its own player, its abilities and what they spawn, and puts them right when the server disagrees, so a dash or a shot answers at once even on a poor link. An ability can also run on the server alone, as one in GDScript does unless its script opts in to prediction.

![The same moment on two players' screens: each is firing at the other](docs/images/networking/two-screens.png)

The server tests a client's hits against the world as that client saw it. Hitscans, lightweight projectiles and blasts fire from graphs or code, with penetration, hitboxes and knockback. Host, join or run a dedicated server, and use the network overlay and the link conditioner to see how it holds up. See [Networking](docs/networking.md) and [Shots](docs/shots.md).

Offline, a `ForgeWorldHistory` keeps the last seconds of a level, so a game can rewind it, deaths and spawns included, and replay it to check it plays the same.

![Fire spreads through the enemies and kills them, then the timeline is dragged back and they are alive again](docs/images/samples/rewind.gif)

### Tags you can manage

Hierarchical gameplay tags (`cue.burn`, `cooldown.skill.dash`) drive requirements, immunities, cooldowns and cue routing. The **Tags** dock edits them across several source files and repairs broken references. See [Gameplay Tags](docs/gameplay-tags.md).

<img src="docs/images/quick-start/tags.png" alt="The Tags dock" width="380">

## Get started

1. Install **Forge Gameplay System** from the editor's **Asset Store** tab, or grab the `.zip` from the [latest release](https://github.com/gamesmiths-guild/forge-godot/releases/latest). The [installation guide](docs/installation.md) has the details.
2. Build, then enable the plugin under **Project Settings → Plugins**.
3. Follow the **[Quick Start](docs/quick-start.md)**: a character, a campfire that burns and a heal ability in about fifteen minutes.

[![The Quick Start result](docs/images/quick-start/quick-start.gif)](docs/quick-start.md)

Requires **Godot 4.8+ .NET** and the **.NET 10 SDK** or later. The plugin is C#, so a game written in GDScript needs them too.

## Samples

![The Statescript demo: projectiles catch fire passing through the bonfire, and a brazier spawns enemies](docs/images/samples/statescript-demo.gif)

The optional `forge_samples` folder holds playable demos. Open `forge_samples/Main.tscn` and pick one from the hub:

| Demo | What it shows |
| --- | --- |
| **Quick Start** | The finished result of the Quick Start guide. |
| **Real-Time 3D** | A character with dash, projectile, shield and reflect, enemies, and fire, water and regen areas, with every ability written in C#. |
| **Turn-Based 2D** | The same effects on a board where time only moves when you do, and a node that implements `IForgeEntity` itself. |
| **Statescript** | The Real-Time 3D demo rebuilt with every ability and the enemy AI as Statescript graphs, plus enemy waves, spreading fire, sounds and juice. |
| **Rewind** | A small arena whose whole state lives in Forge: pause it, drag it back up to five seconds, deaths and spawns included, and replay it against the recording. |
| **Networked Statescript** | The Statescript demo over the network: host, join or run a dedicated server, with each player predicted on its own machine. |
| **Networked Arena** | A first-person deathmatch for up to 20 with five weapons, every ability written in C#: hitscans, projectiles and blasts, headshots, crates the shots go through, and a target range to play alone. |
| **GDScript 3D** | The Real-Time 3D demo with every script in GDScript: the player, enemies, abilities, damage execution, cue handlers and HUD. |
| **Networked GDScript** | The Networked Statescript demo with the menu, the HUD and the player's dash, shield and thorns in GDScript, the dash and the shield predicted. |

The samples use their own tag source. Add it once from the **Tags** dock with **Find Sources** (see [Sample Project](docs/installation.md#sample-project)).

## Documentation

- [Quick Start](docs/quick-start.md) and [Installation](docs/installation.md)
- [Documentation overview](docs/README.md): architecture and how the pieces fit
- [Forge Nodes](docs/nodes.md) and [Forge Resources](docs/resources.md)
- [Statescript](docs/statescript/README.md): graphs, variables, subgraphs, the [node library](docs/statescript/nodes/README.md) and [resolvers](docs/statescript/resolvers/README.md)
- [Networking](docs/networking.md) and [Shots](docs/shots.md): sessions, networked entities, prediction, hits and dedicated servers
- [Gameplay Tags](docs/gameplay-tags.md), [Attribute Set Definitions](docs/attribute-set-definitions.md) and [Helper Classes](docs/helper-classes.md)
- [GDScript](docs/gdscript.md): using Forge from GDScript, and writing abilities, executions, calculators, effect components and cue handlers in it
- [Core Forge documentation](https://github.com/gamesmiths-guild/forge/blob/main/docs/README.md): the concepts behind it all

## Project status

Forge for Godot brings Forge's systems to the editor, multiplayer and GDScript included, and it keeps growing. Version 1.0 comes once it has proved stable in a game project, and until then the API may still change between releases.

**Available:** attributes, effects, tags, abilities, events, cues, Statescript with its editor and Godot node library, the GDScript API, attribute set definitions, effect areas, casts and projectiles, the cue handler library, the tags editor, input actions, world rewind and replays, and networking with replication, prediction, predicted spawns, lag compensation, shots and hitboxes.

## Debugging

The Forge NuGet package ships with [Source Link](https://learn.microsoft.com/en-us/dotnet/standard/library-guidance/sourcelink) and symbols, so you can step into Forge's source while debugging. See [Debugging](docs/README.md#debugging).

## Contributing

Pull requests are welcome. [CONTRIBUTING](CONTRIBUTING.md) explains how to set up, test and send a change. For questions and ideas, use the [discussions](https://github.com/gamesmiths-guild/forge-godot/discussions).

## License

Copyright © Gamesmiths Guild. See [LICENSE](LICENSE) for details.

Third-party code included in this project is listed in [THIRD-PARTY-NOTICES](THIRD-PARTY-NOTICES.md), along with the licenses it is used under.
