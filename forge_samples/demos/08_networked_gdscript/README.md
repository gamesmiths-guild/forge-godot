# Demo 08 — Networked GDScript

The [Networked Statescript](../05_networked_statescript/README.md) demo, with the menu, the HUD and the player's dash, shield and thorns rewritten in GDScript. The level, the controls and the session are the same, so read that README for how the networking works. This one covers what changes when the abilities are GDScript.

The projectile, the enemies, the brazier and the dummies are still demo 05's graphs and scenes, referenced where they are. So is `EffectsLabel.cs`, which lists the player's effects. The player's dry-fire click isn't ported.

## What each script shows

| Script | What it shows |
| --- | --- |
| `abilities/dash_ability.gd` | A predicted ability (`_is_predicted`). It reads the aim from `context.Data`, which `AimInputActivationData` fills with `origin`, `direction` and `target_point`, and moves the body in `_on_fixed_update`, so a correction can run its ticks again. The roll and the woosh are a cue, since a predicted script only shows things through cues. |
| `abilities/shield_ability.gd` | A predicted toggle. Its key raises it through the ability's **Input Action**, and the script lowers it when the owner's `WasInputPressed("skill_3")` comes true on a later tick. That's the input both machines tick with, not this machine's keyboard. Each hit it absorbs plays a cue, for the same reason the dash does. It lets go of its subscriptions in `_on_restore_detach` and takes them again in `_on_restore_attach`. |
| `shield_reduction.gd` | A `ForgeCalculatorScript` for the protection's modifier: from 50% to 80% less damage, by mana, captured live. |
| `abilities/thorns_ability.gd` | A **Server Only** ability: it reads the enemies around the player, which a client sees a moment behind. It gets the damage taken as `context.Data`. |
| `thorns_relay.gd` | A `ForgeEffectComponentScript` on the player's grant effect. It subscribes to the enemies' melee hit and activates thorns with the hit's damage. |
| `cues/dash_cue.gd` | The `ForgeCueScript` behind `cue.dash`. |
| `networked_level.gd`, `player_hud.gd`, `live_bar.gd` | The menu, the session's signals, the HUD and the bars over each player. |

Thorns could trigger on the enemies' melee hit with its own event trigger, even though that hit is raised by the C# `RaiseEvent` component. It would then read the damage from `context.Magnitude`, since the event has no payload to arrive as `context.Data`. The relay activates it instead, so the demo also runs a GDScript effect component over the network.

## Running it

From the hub, or with `-- --demo=8`. Its port is 7779, so a server of each demo can run on one machine. Like demo 05, it takes `--host`, `--join=<address>`, `--dedicated`, `--port=<port>` and `--max-players=<count>` after `--`.

## Layout

| Path | Contents |
| --- | --- |
| `abilities/` | The dash, shield and thorns, each pointing at its GDScript behavior, and the player's grant effect with the thorns relay. |
| `effects/` | The shield's protection, with its scripted calculator. |
| `scenes/` | The level and the player, copied from demo 05 with the scripts swapped. |
| `scripts/` | Everything listed above. |
| `network_manifest.tres` | Demo 05's manifest with this demo's abilities, protection and player scene in their place. |
