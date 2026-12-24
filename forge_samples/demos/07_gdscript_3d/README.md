# Demo 07 — GDScript 3D

The [Real-Time 3D](../01_realtime_3d/README.md) demo again, with every script rewritten in GDScript: the player, the enemies, the projectile, all six abilities, the damage execution, the cue handlers and the HUD. The level, the controls and the rules are the same, so read that README for what each ability and area does. This one covers how the GDScript side reaches Forge.

The project still has to be a .NET one, because the plugin is C#. Nothing here needs you to write C#, though. The attribute sets are the shared C# ones from `shared/scripts/attribute_sets/`, since an attribute set can't be a GDScript class. In your own project you can define them with a `ForgeAttributeSetDefinition` resource instead. The pure-data resources (cooldowns, costs, the shield's protection, the water, heal and regen effects) and the particle scenes are reused from demo 01 and `shared/`. Only the resources that point at a script were copied here.

## How GDScript plugs into Forge

GDScript can't extend a C# class. So each extension point has a C# bridge that you assign in the inspector, and the bridge forwards to a resource whose script extends a GDScript base class:

| Extension point | Bridge | GDScript base | Here |
| --- | --- | --- | --- |
| Ability behavior | `GDScriptAbilityBehavior` | `ForgeAbilityScript` | `scripts/abilities/*.gd` |
| Custom execution | `GDScriptCustomExecution` | `ForgeExecutionScript` | `scripts/damage_execution.gd` |
| Custom calculator | `GDScriptCustomCalculator` | `ForgeCalculatorScript` | Not used here. |
| Effect component | `GDScriptEffectComponent` | `ForgeEffectComponentScript` | Not used here. |
| Cue handler | `GDScriptCueHandler` node | `ForgeCueScript` | `scripts/cues/*.gd` |

Everything else talks to Forge through a `ForgeEntity` node. Its GDScript-facing members are `GetAttributeValue`, `GetAttributeMin`, `GetAttributeMax`, `HasTag`, `GetTags`, `GetAbility`, `TryActivateAbility`, `ApplyEffect`, `ApplyCue`, `ExecuteCue`, `RemoveCue`, `RaiseEvent`, `SubscribeAttribute` and `SubscribeEvent`. They keep their C# names in GDScript. Their parameters are never optional, so pass `null` for the ones you don't need. The [GDScript](../../../docs/gdscript.md) docs page covers the whole API.

## What each script shows

| Script | What it shows |
| --- | --- |
| `character.gd` | `GetAbility` returns a `ForgeAbilityHandle`. `TryActivate(null, direction)` passes the aim direction as activation data, and the projectile and dash read it as `context.Data`. The handle's `IsActive`, `Cancel`, `GetCooldownRemaining`, `GetCooldownDuration` and `GetCost` drive the shield toggle and the action bar. `GetTags` fills the tags label. |
| `enemy.gd` | Chases the player and activates its attack on them with `TryActivate(_player_entity, null)`. Frees itself through `SubscribeAttribute` when Health reaches zero. |
| `abilities/projectile_ability.gd`, `dash_ability.gd` | Read the direction from `context.Data`. The dash counts its 0.25 s down in `_on_update` and ends itself. |
| `abilities/shield_ability.gd` | Keeps the active effect it applied and the two subscriptions it opened, then removes and cancels them in `_on_ended`. |
| `abilities/reflect_ability.gd` | Triggered by `event.damage.taken`, with the event's payload, the damage type, as `context.Data`. It builds one effect with `CreateEffect`, sets its set-by-caller damage, and applies it to everyone nearby with `ApplyTo`. The distance falloff goes in as context data. |
| `abilities/spread_fire_ability.gd` | Triggered by `event.damage.dealt`. It holds the fire effect by path, because the fire effect grants this ability and the two would otherwise load each other. |
| `damage_execution.gd` | Declares its captures with `capture_attribute`, multiplies the incoming damage by the context data, takes it off Health with `AddModifier`, and raises both damage events with `RaiseEvent`, the damage type as the payload. |
| `cues/floating_text_cue.gd`, `cues/particles_cue.gd` | Each one gets the handler node, to add instances to the scene, along with the target and the cue's parameters. |
| `projectile.gd`, `health_bar.gd`, `float_text.gd`, `action_bar_view.gd` | Nodes that read Forge state or apply effects, with nothing to bridge. |

## Layout

| Path | Contents |
| --- | --- |
| `abilities/` | The six abilities, each pointing at its GDScript behavior, plus the player's and the enemy's grant effects. |
| `effects/` | The damage effects (`damage`, `fire`, `projectile_damage`, `reflect_damage`, `enemy_damage`), each running `damage_execution.gd` with its damage type. |
| `scenes/` | The level, the player, the enemy, the projectile, the floating text and the action bar slot. |
| `scripts/` | Everything listed above. |
