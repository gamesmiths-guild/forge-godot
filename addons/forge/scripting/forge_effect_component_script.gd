@abstract
@icon("uid://4q871q1cs3m1")
class_name ForgeEffectComponentScript
extends Resource
## An effect component written in GDScript.
##
## Extend it, override the callbacks you need, and assign an instance to a [GDScriptEffectComponent] in an effect's
## components. Each application that stays active runs its own copy, so variables hold per-application state from
## [method _on_active_effect_added] to [method _on_active_effect_unapplied]. [method _can_apply_effect], and
## [method _on_effect_applied] and [method _on_effect_executed] of an instant effect, run on the shared copy instead.

## Why an active effect stopped applying.
enum RemovalReason { EXPIRED, REMOVED, DESTROYED }


## Return [code]false[/code] to stop the effect from applying to [param target].
func _can_apply_effect(_target, _effect: ForgeEffectSpec) -> bool:
	return true


## Called when the effect becomes active on [param target]. Return [code]false[/code] to have it start inhibited.
func _on_active_effect_added(_target, _effect: ForgeActiveEffect) -> bool:
	return true


## Called after every component handled [method _on_active_effect_added] and the effect finished evaluating.
func _on_post_active_effect_added(_target, _effect: ForgeActiveEffect) -> void:
	pass


## Called when a stack of the effect is unapplied; [param removed] is [code]true[/code] when the effect itself is
## gone.
func _on_active_effect_unapplied(
		_target, _effect: ForgeActiveEffect, _removed: bool, _reason: RemovalReason) -> void:
	pass


## Called when the active effect's level, modifiers, stacks or inhibition change.
func _on_active_effect_changed(_target, _effect: ForgeActiveEffect) -> void:
	pass


## Called when the active effect's owner or source changes: when a new stack brings another owner, and on a client
## when one of them leaves or comes back. One the client doesn't have is [code]null[/code]. Let go of the former one
## here, and take hold of the new one.
func _on_ownership_changed(_target, _effect: ForgeActiveEffect) -> void:
	pass


## Called each time the effect applies, a new stack included.
func _on_effect_applied(_target, _effect: ForgeEffectSpec) -> void:
	pass


## Called each time an instant or periodic effect executes.
func _on_effect_executed(_target, _effect: ForgeEffectSpec) -> void:
	pass


## Captures this application's state for an entity snapshot. The default captures every script variable, copying
## arrays and dictionaries; objects are kept as references.
func _capture_snapshot() -> Variant:
	var snapshot := {}
	for property in get_property_list():
		if property.usage & PROPERTY_USAGE_SCRIPT_VARIABLE:
			snapshot[property.name] = _copy(get(property.name))
	return snapshot


## Puts the state back as [method _capture_snapshot] captured it. It must be silent: change only the script's own
## variables, and apply no effect, raise no event and play no cue.
func _restore_snapshot(snapshot: Variant) -> void:
	for property_name: String in snapshot:
		set(property_name, _copy(snapshot[property_name]))


## Called before a restore puts the entity back: let go of what this application holds outside itself, such as a
## subscription.
func _on_restore_detach(_target, _effect: ForgeActiveEffect) -> void:
	pass


## Called after a restore put the entity back: take hold again of what [method _on_restore_detach] let go of, from
## the restored variables. Like [method _restore_snapshot], it applies no effect, raises no event and plays no cue.
func _on_restore_attach(_target, _effect: ForgeActiveEffect) -> void:
	pass


static func _copy(value: Variant) -> Variant:
	if value is Array or value is Dictionary:
		return value.duplicate(true)
	return value
