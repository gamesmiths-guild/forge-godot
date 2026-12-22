extends ForgeAbilityScript
## Toggles a protective effect that costs mana on activation and again for every hit taken, and drops when mana runs
## low.

const MANA := "CharacterAttributes.Mana"

@export var protection_effect: ForgeEffectData

var _context: ForgeAbilityContext
var _protection: ForgeActiveEffect
var _subscriptions: Array[ForgeSubscription] = []


func _on_started(context: ForgeAbilityContext) -> void:
	if not context.CommitAbility():
		context.End()
		return

	_context = context
	var owner: ForgeEntity = context.Owner
	_protection = context.ApplyEffect(protection_effect, owner)
	owner.ApplyCue("cue.vfx.shield")
	_subscriptions = [
		owner.SubscribeAttribute(MANA, _on_mana_changed),
		owner.SubscribeEvent("event.damage.taken", _on_damage_taken),
	]
	# Raising it may already have spent the last of the mana.
	_on_mana_changed(owner.GetAttributeValue(MANA), 0)


func _on_ended(context: ForgeAbilityContext) -> void:
	if _context == null:
		return

	context.Owner.RemoveCue("cue.vfx.shield", false)
	if _protection != null:
		_protection.Remove()
	for subscription in _subscriptions:
		subscription.Cancel()


func _on_mana_changed(value: int, _change: int) -> void:
	if value < 10:
		_context.End()


func _on_damage_taken(_source: ForgeEntity, _target: ForgeEntity, _magnitude: float, _payload: Variant) -> void:
	_context.CommitCost()
