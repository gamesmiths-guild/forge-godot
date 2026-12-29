# GDScript

Forge for Godot is written in C#, but a game built on it doesn't have to be. GDScript can read and change entities, apply effects, activate abilities, raise and listen to events, and play cues. It can also implement the parts of Forge that are usually code: ability behaviors, custom executions and calculators, effect components and cue handlers.

The project still has to be a .NET one, because the plugin is C#: the .NET build of Godot, the .NET SDK and a `.csproj`, built once (see [Installation](installation.md)). After that you can write the rest in GDScript.

The GDScript 3D sample in `forge_samples/demos/07_gdscript_3d/` is the Real-Time 3D demo rebuilt this way. The Networked GDScript sample in `forge_samples/demos/08_networked_gdscript/` adds a calculator, an effect component and predicted abilities.

## Calling Forge from GDScript

GDScript talks to an entity through its `ForgeEntity` node:

```gdscript
var entity: ForgeEntity = $"Forge Entity"

if entity.HasTag("effect.fire") and entity.GetAttributeValue("CharacterAttributes.Health") < 100:
	entity.ApplyEffect(water_effect, null)
```

Three rules hold across the whole API:

- **Members keep their C# names.** Godot exposes C# members to GDScript as they are written, so they're PascalCase (`GetAttributeValue`, `IsActive`) while your own functions and callbacks are snake_case.
- **No parameter is optional.** Godot doesn't pass C# default values through to GDScript, so every argument has to be given. Pass `null` for the ones you don't need: `entity.ApplyEffect(effect, null)`.
- **Give C# properties an explicit type.** GDScript can't infer the type of a C# property, so `var owner := context.Owner` won't parse. Write `var owner: ForgeEntity = context.Owner`.

Tags and attributes are named by their full keys, such as `"CharacterAttributes.Mana"`, in any case.

An entity that isn't a `ForgeEntity` node, such as one a C# script implements by putting `IForgeEntity` on its body, reaches GDScript as a `ForgeEntityRef`. It has the same members as a `ForgeEntity`, plus `Node`, the entity's node. The same entity always comes as the same `ForgeEntityRef`, so `==` compares them, and anywhere GDScript passes an entity back, it can pass either. A `ForgeEntityRef` isn't a `ForgeEntity`, so if your game has such entities, leave the parameters that may receive one untyped.

### Values from C#

Data that C# hands a script, such as activation data, event payloads and effect context data, arrives converted for GDScript, whatever its C# type:

- Godot types, such as `Vector3`, `Dictionary` or a node, arrive as they are, and so do numbers, strings and booleans.
- Entities arrive as a `ForgeEntity` or a `ForgeEntityRef`.
- Tags arrive as strings, and enums as their integer values.
- C# dictionaries and other collections arrive as a `Dictionary` or an `Array`, with their contents converted.
- Any other object, such as a C# record, arrives as a `Dictionary` of its public properties and fields, named in snake_case. A `HitData(int Amount, string DamageType)` arrives as `{ "amount": 12, "damage_type": "fire" }`, so a script reads `data.damage_type`.

An object is converted into a new dictionary each time it reaches a script.

### ForgeEntity

| Member | Description |
| --- | --- |
| `GetAttributeValue(attribute) -> int` | The attribute's current value. |
| `GetAttributeMin(attribute) -> int`, `GetAttributeMax(attribute) -> int` | Its bounds. |
| `HasTag(tag) -> bool` | Whether the entity has the tag, from its base tags or from an effect. |
| `GetTags() -> PackedStringArray` | Every tag the entity has. |
| `IsInputHeld(action) -> bool`, `WasInputPressed(action) -> bool` | Whether the entity's input holds the action this tick, or pressed it since the last one. This is the input its ticks run with, so a [predicted](#prediction-and-rewind) ability reads it the same on the server and the client. `false` for an entity without an input. |
| `RandomInt(min, max) -> int`, `RandomFloat(min, max) -> float` | Draws from the entity's seeded random: a whole number from `min` to `max`, both included, or a number from `min` up to `max`. A networked client and the server draw the same numbers for the entity on the same tick, so a [predicted](#prediction-and-rewind) script can roll with them. |
| `ApplyEffect(effect_data, source) -> ForgeActiveEffect` | Applies a `ForgeEffectData`, with the entity `source` as its owner and source, or the entity itself for `null`. Returns `null` for an instant effect or one that didn't apply. |
| `GetActiveEffects() -> Array[ForgeActiveEffect]` | The effects active on the entity. |
| `TryActivateAbility(ability_data) -> bool` | Activates an ability the entity was granted. |
| `GetAbility(ability_data) -> ForgeAbilityHandle` | The granted ability, to activate with a target or data, cancel, or show on a HUD. `null` if it wasn't granted. |
| `ApplyCue(cue_tag)`, `ExecuteCue(cue_tag)`, `RemoveCue(cue_tag, interrupted)` | Plays a cue on the entity, with no parameters. |
| `RaiseEvent(event_tag, source, target, magnitude, payload)` | Raises an event on the entity. `payload` can be any value, or `null`. |
| `SubscribeAttribute(attribute, handler) -> ForgeSubscription` | Calls `handler(value: int, change: int)` whenever the attribute's current value changes. |
| `SubscribeEvent(event_tag, handler) -> ForgeSubscription` | Calls `handler(source, target, magnitude: float, payload: Variant)` for every event the entity raises with that tag. A payload raised from C# arrives [converted](#values-from-c), whatever its type. |
| `SubscribeAbilityActivationFailed(handler) -> ForgeSubscription` | Calls `handler(ability: ForgeAbilityHandle, reasons: PackedStringArray)` whenever one of the entity's abilities fails to activate. The reasons name what stopped it, such as `"Cooldown"` or `"InsufficientResources"`. |

The handler can be a method, a lambda or a bound callable. A subscription lasts until you call `Cancel()` on it, so keep it and cancel it when the listener goes away:

```gdscript
var _health: ForgeSubscription

func _ready() -> void:
	_health = entity.SubscribeAttribute("CharacterAttributes.Health", _on_health_changed)

func _exit_tree() -> void:
	_health.Cancel()

func _on_health_changed(value: int, _change: int) -> void:
	if value <= 0:
		queue_free()
```

### ForgeAbilityHandle

`GetAbility` returns a handle to the ability as the entity has it:

| Member | Description |
| --- | --- |
| `IsActive` | Whether an instance is running. |
| `TryActivate(target, data) -> bool` | Activates it on a target entity, passing `data` to its behavior. Either can be `null`. A `bool`, `int`, `float`, `String`, `Vector2` or `Vector3` goes as that C# type, as context data does. A Statescript graph only reads its own activation data types, such as aim data, which GDScript can't build. |
| `Cancel()` | Ends every running instance. |
| `GetCooldownRemaining() -> float`, `GetCooldownDuration() -> float` | The ability's first cooldown, in seconds. Both are 0 when it has none. |
| `GetCost() -> int` | The change its cost makes to the attribute, negative for a spend. 0 when it costs nothing. |

```gdscript
if Input.is_action_just_pressed("skill_1"):
	projectile.TryActivate(null, aim_direction)

cooldown_label.text = "%.1fs" % projectile.GetCooldownRemaining()
```

### Effects with more control

`ApplyEffect` covers the usual case. When an effect needs a set-by-caller magnitude, context data for its executions, or a level, make it from its data first. `CreateEffect` on a `ForgeEffectData` returns a `ForgeEffectSpec` that can be applied to any number of entities:

```gdscript
var effect := damage_effect.CreateEffect(owner, source, 1)
effect.SetSetByCallerMagnitude("set_by_caller.damage", 40.0)
for target in targets:
	effect.ApplyTo(target, falloff)  # The context data, or null.
```

Context data that is a `bool`, `int`, `float`, `String`, `Vector2` or `Vector3` is applied as that C# type, so a C# execution or a Statescript graph reading a `float` sees a `float` passed from GDScript. Write `2.0`, not `2`, when it expects a `float`. An `int` goes as a C# `int`, which holds only 32 bits, so pass larger numbers as a `float` or inside a `Dictionary`. Anything else, such as a `Dictionary`, is applied as a `Variant`.

`ApplyTo` and `ApplyEffect` return a `ForgeActiveEffect` for an effect that stays on the entity. It has `Name`, `IsValid`, `StackCount`, `Level`, `Owner` and `Source`, plus `RemainingDuration` and `TotalDuration` in seconds (-1 for an infinite effect), and `Remove()` takes it off early. As in C#, an effect whose stacks expire one at a time, with `RemoveSingleStackAndRefreshDuration`, loses one stack instead.

## Attribute Sets

An attribute set is data: describe it with an [Attribute Set Definition](attribute-set-definitions.md), then assign the definition to the **Definition** of the entity's [`ForgeAttributeSet`](nodes.md#forgeattributeset) node. The node builds the set from it as the game starts, with no C# class and no build, and its attributes are named by the definition, such as `"CharacterAttributes.Health"`. Starting values per node are set in the node's inspector, as for a C# set.

For logic a set needs, such as keeping one attribute below another, assign a resource whose script extends `ForgeAttributeSetScript` to the node's **Hooks**. Each set runs its own copy.

```gdscript
extends ForgeAttributeSetScript

func _on_attribute_changed(attributes: ForgeAttributes, attribute: String, _change: int) -> void:
	if attribute == "MaxHealth":
		attributes.SetMaxValue("Health", attributes.GetValue("MaxHealth"))
```

`attribute` is the attribute's name in the definition. `attributes` names them the same way, in any case:

| Member | Description |
| --- | --- |
| `GetValue(attribute) -> int` | The current value, with every modifier on it. |
| `GetBaseValue(attribute) -> int` | The value without the modifiers of effects that last. |
| `GetMin(attribute) -> int`, `GetMax(attribute) -> int` | The attribute's bounds. |
| `SetBaseValue(attribute, value)`, `AddToBaseValue(attribute, value)` | Changes the base value, clamped to the bounds. |
| `SetMinValue(attribute, value)`, `SetMaxValue(attribute, value)` | Changes a bound. |

`_on_effect_executing(attributes)` and `_on_effect_executed(attributes)` run just before and just after an effect executes on the entity: an instant effect's application, or one period of a periodic effect. `_on_effect_executed` runs before the effect's components and cues hear of it, so it suits a meta attribute:

```gdscript
func _on_effect_executed(attributes: ForgeAttributes) -> void:
	attributes.AddToBaseValue("Health", -attributes.GetBaseValue("IncomingDamage"))
	attributes.SetBaseValue("IncomingDamage", 0)
```

The hooks run inside the simulation, so in a [predicted](#prediction-and-rewind) game keep their script free of state of its own and change attributes only through `attributes`.

## Ability Behaviors

An ability's behavior is the code that runs while it's active. To write one in GDScript:

1. Create a script that extends `ForgeAbilityScript` and give it a `class_name`, so the inspector can offer it.
2. Override the callbacks you need.
3. In the `ForgeAbilityData`, set **Ability Behavior** to a new `GDScriptAbilityBehavior`, and its **Behavior** to a new instance of your script.

```gdscript
class_name FireballAbility
extends ForgeAbilityScript

@export var fireball_scene: PackedScene


func _on_started(context: ForgeAbilityContext) -> void:
	if not context.CommitAbility():
		context.End()
		return

	var owner: ForgeEntity = context.Owner
	var fireball := fireball_scene.instantiate()
	owner.get_tree().current_scene.add_child(fireball)
	fireball.launch(context.Data, owner)
	context.End()
```

| Callback | Called |
| --- | --- |
| `_on_started(context)` | When the ability activates. |
| `_on_ended(context)` | When it ends, whether it ended itself or was cancelled. |
| `_on_update(delta)` | Every frame while it's active. |
| `_on_fixed_update(delta)` | Every physics tick while it's active. |

Every instance of the ability runs its own copy of the script, so its variables hold that instance's state. The copy has its own arrays and dictionaries, but shares the resources the script refers to, such as an effect's data. Exported variables are set in the inspector, on the script instance inside the behavior.

`ForgeAbilityContext` is the instance as the callbacks see it:

| Member | Description |
| --- | --- |
| `Owner`, `Source`, `Target` | The entities involved. `Target` is the one the ability was activated on, or the event's target for a triggered ability. |
| `Level`, `Magnitude` | The ability's level, and the magnitude it was activated with, such as a triggering event's. |
| `Data` | The data passed to `TryActivate`, the triggering event's payload, or the aim an input binding built (see [Aim from Input](#aim-from-input)). Data from C# arrives [converted](#values-from-c). `null` when there's none. |
| `CommitAbility()`, `CommitCost()`, `CommitCooldown()` | Pay the cost and start the cooldown, together or separately. Each returns `false` if it couldn't. |
| `End()` | Ends this instance. |
| `ApplyEffect(effect_data, target) -> ForgeActiveEffect` | Applies an effect with the ability's owner, source and level. |
| `CreateEffect(effect_data) -> ForgeEffectSpec` | Makes an effect with the ability's owner, source and level, for [more control](#effects-with-more-control). In a networked game it also keeps a source the client doesn't have. |

### Event Triggers and Payloads

An ability triggered by an event receives the event's payload as `context.Data`. The thorns in the sample only reflect physical damage:

```gdscript
func _on_started(context: ForgeAbilityContext) -> void:
	if context.Data != DamageExecution.DamageType.PHYSICAL or not context.CommitAbility():
		context.End()
		return
	...
```

Any event with the trigger's tag triggers the ability, whether GDScript raised it with `RaiseEvent` or C# raised it with a typed payload of its own, which arrives [converted](#values-from-c).

### Aim from Input

An ability bound to an input action, with **Input Activation Data** set to `AimInputActivationData` or `Aim2DInputActivationData`, receives the aim as a dictionary with `origin`, `direction` and `target_point`, as `Vector3` or `Vector2`:

```gdscript
func _on_started(context: ForgeAbilityContext) -> void:
	var aim: Dictionary = context.Data
	_launch(aim.origin, aim.direction)
```

Any other activation data from C#, such as what a Statescript graph's activation data provider passes, arrives [converted](#values-from-c) the same way.

### Prediction and Rewind

A scripted ability runs on the server alone unless its script says it can be predicted. Override `_is_predicted` to return `true`, and entity snapshots capture its run:

- On a networked client, the player's own ability runs at once, ahead of the server, and is put right when the server disagrees. See [Its own player](networking.md#its-own-player).
- A [`ForgeWorldHistory`](nodes.md#forgeworldhistory) rewind brings the run back as it was.

A correction or a rewind puts the run back and runs its ticks again, so a predicted script has to come out the same every time:

- Keep the run's state in the script's variables.
- Count time in `_on_fixed_update`, not `_on_update`.
- Change gameplay only through effects, tags, attributes and events, and show things only through cues. A correction doesn't repeat cues it already showed, but it would repeat a scene the script instantiates or a node it moves.
- Roll with the owner's `RandomInt` and `RandomFloat`, not `randf()` and its kin: those would roll differently when the ticks run again, and differently on each machine.
- Read input with the owner's `WasInputPressed` and `IsInputHeld` in `_on_fixed_update`, not with Godot's `Input`: the server doesn't have this machine's keys, and the ticks run again would read them as they are now.

```gdscript
class_name ChargeAbility
extends ForgeAbilityScript

@export var charged_effect: ForgeEffectData

var _context: ForgeAbilityContext
var _ticks := 0


func _is_predicted() -> bool:
	return true


func _on_started(context: ForgeAbilityContext) -> void:
	_context = context


func _on_fixed_update(_delta: float) -> void:
	_ticks += 1
	if _ticks == 30:
		_context.ApplyEffect(charged_effect, _context.Owner)
		_context.End()
```

By default, a snapshot captures every script variable. Arrays and dictionaries are copied, and objects are kept as references. Override these when a run needs more:

| Method | Called |
| --- | --- |
| `_capture_snapshot() -> Variant` | For an entity snapshot. Returns what `_restore_snapshot` needs. |
| `_restore_snapshot(snapshot)` | To put the run back. Change only the script's own variables: apply no effect, raise no event and play no cue. |
| `_drop_run()` | When a restore goes back to before the run started. The run stops without `_on_ended`. |
| `_on_restore_detach()`, `_on_restore_attach()` | Around a restore: let go of what the run holds outside itself, such as a subscription, then take it again from the restored variables. |

A script that subscribes must cancel its subscriptions in `_on_restore_detach` and make them again in `_on_restore_attach`. Otherwise a run brought back after it ended hears nothing, and a dropped one goes on listening.

## Custom Executions

A custom execution is the code behind an effect that computes its own changes, such as damage reduced by armor. To write one in GDScript, extend `ForgeExecutionScript`, and add a `GDScriptCustomExecution` with your script as its **Execution** to the effect's **Executions**.

Declare the attributes it reads with `capture_attribute` in member initializers. It returns the index to read the value back with. Then implement `_execute`:

```gdscript
class_name ArmorDamageExecution
extends ForgeExecutionScript

var _incoming := capture_attribute("MetaAttributes.IncomingDamage", CaptureSource.TARGET, true)
var _armor := capture_attribute("CharacterAttributes.Armor", CaptureSource.TARGET, false)


func _execute(context: ForgeExecutionContext) -> void:
	var damage := maxf(context.GetCapturedValue(_incoming) - context.GetCapturedValue(_armor), 0)
	context.AddModifier("CharacterAttributes.Health", Operation.FLAT_BONUS, -damage)
```

A snapshot capture keeps the value from when the effect was applied. A live one reads it when the execution runs.

`ForgeExecutionContext` has the effect's `Owner`, `Source`, `Target` and `Level`, plus the members below. `Owner` and `Source` are `null` once that entity is freed, as when a burn outlives whoever lit it.

| Member | Description |
| --- | --- |
| `GetCapturedValue(capture) -> int` | A captured attribute, including the effect's own pending changes to it. |
| `GetContextData() -> Variant` | The context data the effect was applied with, or `null`. Data applied from C# arrives [converted](#values-from-c), whatever its type. Data applied from GDScript reaches a C# execution as its [C# type](#effects-with-more-control) when it has one, and as a `Variant` otherwise. |
| `AddModifier(attribute, operation, magnitude)` | Changes one of the target's attributes. `operation` is `Operation.FLAT_BONUS`, `PERCENT_BONUS` or `OVERRIDE`. |

An execution runs for every application of its effect. The sample's damage execution also raises the damage events from `_execute`, with the damage type as the payload.

## Custom Calculators

A custom calculator works out a modifier's magnitude in code, such as a heal that grows with the caster's wisdom. To write one in GDScript, extend `ForgeCalculatorScript`. Then set a `ForgeModifier`'s **Calculation Type** to **Custom Calculator Class**, and its **Custom Calculator Class** to a `GDScriptCustomCalculator` with your script as its **Calculator**.

It captures attributes the way an execution does. `_calculate` returns the base magnitude, and the modifier's coefficient and additive values apply on top:

```gdscript
class_name WisdomHealCalculator
extends ForgeCalculatorScript

var _wisdom := capture_attribute("CharacterAttributes.Wisdom", CaptureSource.SOURCE, true)


func _calculate(context: ForgeCalculatorContext) -> float:
	return context.GetCapturedValue(_wisdom) * 2.0 + context.Level * 5.0
```

`ForgeCalculatorContext` has what an execution's context has except `AddModifier`: the effect's `Owner`, `Source`, `Target` and `Level`, `GetCapturedValue` and `GetContextData`. While the effect is active, a live capture is read again whenever its attribute changes, and the modifier follows it. The context holds for the call only, and the next call reuses it, for an execution too: read what you need from it during the call rather than keeping it.

## Effect Components

An effect component adds behavior to an effect: a condition for applying it, or something it does while it's active. To write one in GDScript, extend `ForgeEffectComponentScript`, and add a `GDScriptEffectComponent` with your script as its **Component** to the effect's **Components**. Override only the callbacks you need:

```gdscript
class_name BreakAfterHitsComponent
extends ForgeEffectComponentScript
## Ends the effect once its target has taken a number of hits.

@export var hits := 3

var _active: ForgeActiveEffect
var _subscription: ForgeSubscription
var _taken := 0


func _on_active_effect_added(target: ForgeEntity, effect: ForgeActiveEffect) -> bool:
	_active = effect
	_subscription = target.SubscribeEvent("event.damage.taken", _on_hit)
	return true


func _on_active_effect_unapplied(
		_target: ForgeEntity, _effect: ForgeActiveEffect, removed: bool, _reason: RemovalReason) -> void:
	if removed:
		_subscription.Cancel()


func _on_hit(_source: ForgeEntity, _target: ForgeEntity, _magnitude: float, _payload: Variant) -> void:
	_taken += 1
	if _taken == hits:
		_active.Remove()
```

| Callback | Called |
| --- | --- |
| `_can_apply_effect(target, effect) -> bool` | Before the effect applies. Return `false` to refuse it. |
| `_on_active_effect_added(target, effect) -> bool` | When the effect becomes active. Return `false` to have it start inhibited. |
| `_on_post_active_effect_added(target, effect)` | After every component handled the effect becoming active. |
| `_on_active_effect_changed(target, effect)` | When the active effect's level, modifiers, stacks or inhibition change. |
| `_on_ownership_changed(target, effect)` | When the active effect's owner or source changes: when a new stack brings another owner, and on a client when one of them leaves or comes back. One the client doesn't have is `null`. |
| `_on_active_effect_unapplied(target, effect, removed, reason)` | When a stack is unapplied. `removed` is `true` when the effect itself is gone, and `reason` is `RemovalReason.EXPIRED`, `REMOVED` or `DESTROYED`. |
| `_on_effect_applied(target, effect)` | Each time the effect applies, a new stack included. |
| `_on_effect_executed(target, effect)` | Each time an instant or periodic effect executes. |

`effect` is a `ForgeEffectSpec` in `_can_apply_effect`, `_on_effect_applied` and `_on_effect_executed`, and a `ForgeActiveEffect` in the others. Both have the effect's `Owner`, `Source` and `Level`.

Each application that stays active runs its own copy of the script, so its variables hold that application's state from `_on_active_effect_added` to `_on_active_effect_unapplied`. `_can_apply_effect`, and `_on_effect_applied` and `_on_effect_executed` of an instant effect, run on the effect's shared copy instead, so keep state out of them.

On a networked client, components run only for the effects on the client's own player. A correction puts each copy back and runs the ticks again, so follow the [prediction rules](#prediction-and-rewind) for abilities. The same hooks put a copy back: `_capture_snapshot` and `_restore_snapshot`, which by default capture every script variable, and `_on_restore_detach(target, effect)` and `_on_restore_attach(target, effect)`. A component that subscribes, like the one above, has to cancel its subscription in `_on_restore_detach` and make it again in `_on_restore_attach` to be put back right.

## Cue Handlers

A cue handler turns a cue into something the player sees or hears. The plugin ships [handlers](nodes.md#cue-handler-library) for the common cases. To write your own in GDScript, extend `ForgeCueScript`, add a `GDScriptCueHandler` node to the scene, set its **Cue Tag**, and set its **Handler** to your script:

```gdscript
class_name DamageNumberCue
extends ForgeCueScript

@export var number_scene: PackedScene


func _on_execute(handler: Node, target: ForgeEntity, parameters: ForgeCueParameters) -> void:
	if parameters == null:
		return

	var number := number_scene.instantiate()
	number.text = str(parameters.Magnitude)
	handler.add_child(number)
	number.global_position = (target.get_parent() as Node3D).global_position + Vector3.UP * 3
```

| Callback | Called |
| --- | --- |
| `_on_apply(handler, target, parameters)` | When a lasting effect carrying the cue is applied. |
| `_on_execute(handler, target, parameters)` | When the cue is executed: an instant effect, a periodic tick, or `ExecuteCue`. |
| `_on_update(handler, target, parameters)` | When the values behind an applied cue change. |
| `_on_remove(handler, target, interrupted)` | When the effect carrying it is removed. |

`handler` is the `GDScriptCueHandler` node, to add instances to the scene and reach the tree. `target` is the entity the cue plays on, and the callbacks only run while it's alive. `parameters` has `Magnitude`, `NormalizedMagnitude` and `Source`, and is `null` for a cue played without any. Each handler node runs its own copy of the script.

## Networking

GDScript works with [Networking](networking.md) the way C# does. The server simulates, and clients show what it sends. A script that runs on every machine, such as a player script or a HUD, sees different things depending on where it runs.

**Reading entities** works everywhere. On a client, `GetAttributeValue`, `HasTag`, `GetTags` and `SubscribeAttribute` read the values the server sent, so health bars and tag checks need nothing special. `IsMirror`, `IsPredicted`, `NetworkOwner` and `Networked` tell a script which kind of copy it's on.

**Changing entities** is the server's job:

- **Effects.** On a client, `entity.ApplyEffect`, `effect.ApplyTo` and `context.ApplyEffect` are refused on a mirror, and on the player outside its own ticks: nothing applies, and they return `null`. A [predicted](#prediction-and-rewind) ability applies effects to its own player from its ticks, as the server does.
- **Events.** `RaiseEvent` raises the event only on the machine that calls it. Clients never send events to the server.
- **Activation.** A client sends the server its input, not method calls, so `TryActivate` and `TryActivateAbility` called on a client never reach the server. Bind the player's abilities to input instead, with **Input Action** on the `ForgeAbilityData`, and set **Input Activation Data** to have the aim [reach the script](#aim-from-input). The server activates them from the client's input, and a predicted ability runs on the client at once too. On a mirror, which starts none of its own abilities, nothing activates.

**Where scripts run:**

| Script | Server | Client |
| --- | --- | --- |
| `ForgeAbilityScript` | Runs. | Runs only for the client's own player, when the script is [predicted](#prediction-and-rewind). |
| `ForgeExecutionScript` | Runs. | Only for effects the client's own player applies in its predicted ticks. Everywhere else, what it did arrives as attribute values. |
| `ForgeCalculatorScript` | Runs. | Only for the modifiers of effects on the client's own player. Everywhere else, what it worked out arrives as attribute values. |
| `ForgeEffectComponentScript` | Runs. | Only for the effects on the client's own player. Mirrors run no components. |
| `ForgeCueScript` | Runs. | Runs, as the server's cues arrive. Custom parameters don't travel, but `ForgeCueParameters` has none. |

A scripted ability isn't copied to mirrors the way a [Statescript graph](networking.md#graphs-on-a-client) is. Other players see what it did through the entity's state, its body and its cues.

**The session.** A script can call `Host`, `Join` and `Leave` on a `ForgeNetworkSession` and connect to its signals, such as `Connected`, `PeerJoined` and `LocalPlayerChanged`. `Host` takes its argument: `session.Host(false)`.

**Effect context data.** The context data an effect was applied with stays on the server unless it's [registered](networking.md#effects-on-a-client), which is all a GDScript execution needs. For clients' copies of the effects to hold it too, turn on **Replicate Script Context Data** on the `ForgeNetworkSession`, on both ends. It covers what `ApplyTo` applies: the simple types it applies as C# types, and anything else in a `Variant`, which travels as Godot serializes it, without objects. Data of those types that C# applies travels too, so check that none of it is meant for the server alone. A type C# registers with `RegisterEffectContext` keeps that registration.

**Activation data.** The same option covers the data a script activates an ability with, through `TryActivate` or the payload of a `RaiseEvent` that triggers it. When the server starts a run that way for a player's entity, the player's client takes the run in with its data if the ability is [predicted](#prediction-and-rewind). With the option off, it starts there with none. A type C# registers with [`RegisterActivationData`](networking.md#its-own-player) keeps that registration.

**Input events.** A discrete choice that isn't an input action, such as a menu pick or an emote, triggers abilities as an [input event](networking.md#what-a-client-sends). List the tags players may raise under **Input Event Tags** on the `ForgeNetworkSession`, on both ends, then raise one from a script:

```gdscript
session.RaiseInputEvent("input.emote.wave")
```

A client sends it with its next tick's input, and its predicted player raises it in that tick, as the server's copy does. The server, and a game offline, raise it in the next tick of the session's `LocalPlayer`. Abilities bound to an input action don't need it.

## Limitations

- **Calls cross between C# and GDScript.** A calculator's call costs about a microsecond on a desktop and an execution's about one and a half, besides what the script itself does, so keep executions, calculators and components light: an execution runs for every application of its effect, a calculator whenever its modifier is worked out, and a component on every change to its effect.
