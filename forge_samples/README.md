# Forge Samples

Sample scenes demonstrating Forge for Godot: attributes, effects, gameplay tags, abilities, events, cues, Statescript, GDScript, rewind and networking, in both 2D and 3D.

This folder is optional. Deleting it has no effect on the plugin.

## Registering the sample tags

The samples rely on gameplay tags such as `cooldown.skill.dash` and `cue.vfx.fire`, declared in `forge_samples_tags.tres`.

Add that file as a tag source, once:

1. Open the **Tags** dock in the Godot editor.
2. Click **Find Sources** and confirm, or use **Add Existing** and select `forge_samples/forge_samples_tags.tres`.

The sample tags then resolve everywhere and appear under their own header in the dock, next to your own. They are never copied into your project's other tag files, and removing the source takes them out again in one click without deleting anything.

Without this step the sample scenes will fail to resolve their tags at runtime.

## Running the samples

Open `forge_samples/Main.tscn` and run it. The hub scene lists every demo and loads the one you pick.

`--demo=` and a demo's number, after Godot's own `--`, skips the hub and opens that demo, so `-- --demo=6` opens the Networked Arena. An exported game can't be given a scene path on the command line, since Godot's export templates are built without path overrides, so this is how an exported build runs a networked demo as a dedicated server:

```powershell
& ".\Forge Godot Plugin.exe" --headless -- --demo=5 --dedicated
& ".\Forge Godot Plugin.exe" --headless -- --demo=6 --dedicated
& ".\Forge Godot Plugin.exe" --headless -- --demo=8 --dedicated
```

The networked demos listen on different ports, 7777 to 7779, so a server of each can run on one machine. See each demo's README for the arguments it reads.

This repository's project runs its physics at 64 Hz, a power of two, as [Networking](../docs/networking.md) recommends. A project the samples are installed into keeps its own rate, 60 by default: set `physics/common/physics_ticks_per_second` to 64 to run the demos as they were made.

## Layout

| Path | Contents |
| --- | --- |
| `hub/` | The demo hub, plus one `DemoEntry` resource per demo under `entries/`. |
| `demos/00_quick_start/` | The finished result of the [Quick Start guide](../docs/quick-start.md): a campfire that burns and a heal built as a Statescript graph. |
| `demos/01_realtime_3d/` | 3D character, enemies, and the player ability set (dash, projectile, reflect, shield). |
| `demos/02_turnbased_2d/` | 2D character, effect areas, floating text and particle cue handlers. |
| `demos/03_statescript/` | The Real-Time 3D demo's abilities and enemy rebuilt as Statescript graphs, on the level Demo 05 plays over the network. |
| `demos/04_rewind/` | A small arena whose whole state lives in Forge, so a `ForgeWorldHistory` can pause it and roll it back up to five seconds, deaths and spawns included. |
| `demos/05_networked_statescript/` | The Statescript demo over the network: host, join or run a dedicated server, with a predicted player per peer and the server's enemies, shots and dummies replicated to every client. |
| `demos/06_networked_arena/` | A first-person deathmatch for up to 20 over the network, every ability a C# behavior: hitscans, projectiles and blasts, hitboxes, crates the shots go through, and strafing dummies. |
| `demos/07_gdscript_3d/` | The Real-Time 3D demo with every script in GDScript: the player, enemies, abilities, damage execution, cue handlers and HUD. |
| `demos/08_networked_gdscript/` | The Networked Statescript demo with the menu, the HUD and the player's dash, shield and thorns in GDScript. |
| `shared/` | Attribute sets, shared effect resources, custom executions and calculators, and the sound files under `audio/`. |

Each demo folder has a README of its own that walks through what is in it.

## Adding a demo

The hub is data-driven. Add a `DemoEntry` resource under `hub/entries/` — title, tagline, blurb, highlights, accent colour and the scene to load — then append it to the `Demos` array on the `Hub` node. No code changes.

## A note on `[GlobalClass]`

Sample scripts such as `DashAbilityBehavior` and `ParticlesCueHandler2D` are marked `[GlobalClass]`, so they appear in the editor's node and resource creation dialogs alongside your own types. If that clutter isn't wanted, skip this folder when installing the plugin, or delete it once you're done reading the code.

## Sound credits

The files in `shared/audio/` are based on the [Freesound](https://freesound.org) sounds below. Their authors dedicated them to the public domain under [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/), so they can be reused for any purpose without credit; they are credited here as a courtesy.

| File | Original sound | Author |
| --- | --- | --- |
| `blast.ogg` | [EMP Blast](https://freesound.org/people/Qvantor/sounds/881278/) | Qvantor |
| `bonfire-loop.ogg` | [Fireplace](https://freesound.org/people/myLoop/sounds/852107/) | myLoop |
| `brazier-toggle.ogg` | [Light Fire Sound.wav](https://freesound.org/people/Wdomino/sounds/507724/) | Wdomino |
| `death.ogg` | [Retro, Underwater Explosion](https://freesound.org/people/LilMati/sounds/459150/) | LilMati |
| `ember-landing.ogg` | [light bulb glass burst drop on floor2.wav](https://freesound.org/people/kyles/sounds/637659/) | kyles |
| `ember-launch.ogg` | [flame burst ignite bbq barbecue.flac](https://freesound.org/people/kyles/sounds/637533/) | kyles |
| `explosion.ogg` | [Explosion (Pas).wav](https://freesound.org/people/studiomandragore/sounds/401628/) | studiomandragore |
| `fire-loop.ogg` | [Ambiance_Fire_Bushes_Loop_Stereo.wav](https://freesound.org/people/Nox_Sound/sounds/564621/) | Nox_Sound |
| `fizzle.ogg` | [Click (1).mp3](https://freesound.org/people/7778/sounds/202314/) | 7778 |
| `gunshot.ogg` | [Heathers Gunshot Effect2.wav](https://freesound.org/people/okieactor/sounds/415912/) | okieactor |
| `heal.ogg` | [Heal - Rpg](https://freesound.org/people/colorsCrimsonTears/sounds/562292/) | colorsCrimsonTears |
| `healing-loop.ogg` | [crystal_loop.wav](https://freesound.org/people/markians/sounds/511773/) | markians |
| `hit.ogg` | [Blocking Arm With Hand](https://freesound.org/people/mmasonghi/sounds/321810/) | mmasonghi |
| `laser.ogg` | [gun9.wav](https://freesound.org/people/Tissman/sounds/456169/) | Tissman |
| `quench.ogg` | [04-Vapor.wav](https://freesound.org/people/HidroLion/sounds/491706/) | HidroLion |
| `reflect.ogg` | [Buffer Spell](https://freesound.org/people/deleted_user_3277771/sounds/176741/) | deleted_user_3277771 |
| `shield-hit.ogg` | [Iron Hits.wav](https://freesound.org/people/Mrthenoronha/sounds/371353/) | Mrthenoronha |
| `shield-loop.ogg` | [EnergyShield.mp3](https://freesound.org/people/Beussa/sounds/659967/) | Beussa |
| `shot.ogg` | [ToyGun 007.MP3](https://freesound.org/people/VKProduktion/sounds/215848/) | VKProduktion |
| `shotgun.ogg` | [shotgun.wav](https://freesound.org/people/Marregheriti/sounds/266105/) | Marregheriti |
| `swing.ogg` | [Swinging axe.mp3](https://freesound.org/people/ZHR%C3%98/sounds/514162/) | ZHRØ |
| `water-dripping-loop.ogg` | [water dripping.mp3](https://freesound.org/people/sonscharcruterie/sounds/536188/) | sonscharcruterie |
| `woosh.ogg` | [Woosh_2](https://freesound.org/people/gulfstreamav/sounds/842511/) | gulfstreamav |
