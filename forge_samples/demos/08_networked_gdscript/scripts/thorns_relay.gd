extends ForgeEffectComponentScript
## Activates thorns from every melee hit the player takes, with the damage as its data.
##
## A GDScript ability's event trigger only fires on events GDScript raises, and the enemies' melee hit is raised by the
## C# RaiseEvent component, so this component listens for it instead. It runs on the server, and on the player's own
## client, where no melee hit is ever raised: a correction lets go of the subscription and takes it again.

@export var thorns_ability: ForgeAbilityData

var _target: ForgeEntity
var _subscription: ForgeSubscription


func _on_active_effect_added(target: ForgeEntity, _effect: ForgeActiveEffect) -> bool:
	_target = target
	_subscribe()
	return true


func _on_active_effect_unapplied(
		_target_entity: ForgeEntity, _effect: ForgeActiveEffect, removed: bool, _reason: RemovalReason) -> void:
	if removed:
		_subscription.Cancel()


func _on_restore_detach(_target_entity: ForgeEntity, _effect: ForgeActiveEffect) -> void:
	_subscription.Cancel()


func _on_restore_attach(_target_entity: ForgeEntity, _effect: ForgeActiveEffect) -> void:
	_subscribe()


func _subscribe() -> void:
	_subscription = _target.SubscribeEvent("event.hit.melee", _on_melee_hit)


func _on_melee_hit(source: ForgeEntity, _hit: ForgeEntity, magnitude: float, _payload: Variant) -> void:
	var thorns := _target.GetAbility(thorns_ability)
	if thorns != null:
		thorns.TryActivate(source, magnitude)
