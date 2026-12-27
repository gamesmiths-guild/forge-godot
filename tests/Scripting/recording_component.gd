extends ForgeEffectComponentScript
## Logs each callback into its target's "log" meta, refuses targets with a "blocked" meta, and counts the changes its
## own copy saw.

var changes := 0


func _can_apply_effect(target: ForgeEntity, effect: ForgeEffectSpec) -> bool:
	_log(target, "can_apply level=%d owner=%s" % [effect.Level, effect.Owner == target])
	return not target.has_meta("blocked")


func _on_active_effect_added(target: ForgeEntity, effect: ForgeActiveEffect) -> bool:
	target.set_meta("component", self)
	_log(target, "added stacks=%d level=%d" % [effect.StackCount, effect.Level])
	return true


func _on_post_active_effect_added(target: ForgeEntity, _effect: ForgeActiveEffect) -> void:
	_log(target, "post_added")


func _on_active_effect_changed(target: ForgeEntity, _effect: ForgeActiveEffect) -> void:
	changes += 1
	_log(target, "changed %d" % changes)


func _on_active_effect_unapplied(
		target: ForgeEntity, _effect: ForgeActiveEffect, removed: bool, reason: RemovalReason) -> void:
	_log(target, "unapplied removed=%s reason=%s" % [removed, RemovalReason.find_key(reason)])


func _on_ownership_changed(target: ForgeEntity, effect: ForgeActiveEffect) -> void:
	_log(target, "owned owner=%s" % [effect.Owner == target])


func _on_effect_applied(target: ForgeEntity, _effect: ForgeEffectSpec) -> void:
	_log(target, "applied")


func _on_effect_executed(target: ForgeEntity, _effect: ForgeEffectSpec) -> void:
	_log(target, "executed")


func _on_restore_detach(target: ForgeEntity, _effect: ForgeActiveEffect) -> void:
	_log(target, "detach")


func _on_restore_attach(target: ForgeEntity, _effect: ForgeActiveEffect) -> void:
	_log(target, "attach")


func _log(target: ForgeEntity, line: String) -> void:
	var entries: Array = target.get_meta("log", [])
	entries.append(line)
	target.set_meta("log", entries)
