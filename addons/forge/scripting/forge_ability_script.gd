@abstract
@icon("uid://buk4ry14t5rab")
class_name ForgeAbilityScript
extends Resource
## An ability behavior written in GDScript.
##
## Extend it, override the callbacks you need, and assign an instance to a [GDScriptAbilityBehavior] as the
## ability's behavior. Each instance of the ability runs its own copy, so variables hold per-instance state.
## [br][br]
## Forge's C# members keep their C# names in GDScript: [code]context.CommitAbility()[/code],
## [code]entity.GetAttributeValue("CharacterAttributes.Mana")[/code].
## [br][br]
## To let a networked client predict the ability, and a rewind bring it back, override [method _is_predicted].


## Called when the ability starts.
func _on_started(_context: ForgeAbilityContext) -> void:
	pass


## Called when the ability ends, whether it ended itself or was cancelled.
func _on_ended(_context: ForgeAbilityContext) -> void:
	pass


## Called every frame while the ability is active.
func _on_update(_delta: float) -> void:
	pass


## Called every physics tick while the ability is active.
func _on_fixed_update(_delta: float) -> void:
	pass


## Return [code]true[/code] when the ability can be predicted and rolled back: entity snapshots then capture its
## run, so the client that owns the entity runs it ahead of the server, and a rewind brings it back. Otherwise it
## runs on the server alone.
## [br][br]
## A predicted script keeps its run's state in its variables, counts time in [method _on_fixed_update], changes
## gameplay only through effects, tags, attributes and events, and shows things only through cues: a correction runs
## its ticks again.
func _is_predicted() -> bool:
	return false


## Captures the run for an entity snapshot. The default captures every script variable, copying arrays and
## dictionaries; objects are kept as references.
func _capture_snapshot() -> Variant:
	var snapshot := {}
	for property in get_property_list():
		if property.usage & PROPERTY_USAGE_SCRIPT_VARIABLE:
			snapshot[property.name] = _copy(get(property.name))
	return snapshot


## Puts the run back as [method _capture_snapshot] captured it. It must be silent: change only the script's own
## variables, and apply no effect, raise no event and play no cue.
func _restore_snapshot(snapshot: Variant) -> void:
	for property_name: String in snapshot:
		set(property_name, _copy(snapshot[property_name]))


## Called when a restore goes back to before the run started: the run stops without [method _on_ended].
func _drop_run() -> void:
	pass


## Called before a restore puts the entity back: let go of what the run holds outside itself, such as a
## subscription.
func _on_restore_detach() -> void:
	pass


## Called after a restore put the entity back: take hold again of what [method _on_restore_detach] let go of, from
## the restored variables. Like [method _restore_snapshot], it applies no effect, raises no event and plays no cue.
func _on_restore_attach() -> void:
	pass


static func _copy(value: Variant) -> Variant:
	if value is Array or value is Dictionary:
		return value.duplicate(true)
	return value
