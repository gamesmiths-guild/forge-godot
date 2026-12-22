extends ForgeAbilityScript
## Raises a protective bubble that costs mana up front and again for every hit taken. Pressing its key again lowers
## it, and it drops when mana runs low. Predicted: raising and lowering it answer at once.

const MANA := "CharacterAttributes.Mana"
const ACTION := "skill_3"

@export var protection_effect: ForgeEffectData

var _context: ForgeAbilityContext
var _protection: ForgeActiveEffect
var _subscriptions: Array[ForgeSubscription] = []
var _ticks := 0


func _is_predicted() -> bool:
	return true


func _on_started(context: ForgeAbilityContext) -> void:
	if not context.CommitAbility():
		context.End()
		return

	_context = context
	var owner: ForgeEntity = context.Owner
	_protection = context.ApplyEffect(protection_effect, owner)
	owner.ApplyCue("cue.vfx.shield")
	owner.ApplyCue("cue.sfx.shield")
	_subscribe()
	# Raising it may already have spent the last of the mana.
	_on_mana_changed(owner.GetAttributeValue(MANA), 0)


func _on_fixed_update(_delta: float) -> void:
	if _context == null:
		return

	# The press that raised the shield is in the tick it started on, so only a later one lowers it.
	_ticks += 1
	var owner: ForgeEntity = _context.Owner
	if _ticks > 1 and owner.WasInputPressed(ACTION):
		_context.End()


func _on_ended(context: ForgeAbilityContext) -> void:
	if _context == null:
		return

	var owner: ForgeEntity = context.Owner
	owner.RemoveCue("cue.vfx.shield", false)
	owner.RemoveCue("cue.sfx.shield", false)
	if _protection != null:
		_protection.Remove()
	_unsubscribe()


func _on_restore_detach() -> void:
	_unsubscribe()


func _on_restore_attach() -> void:
	if _context != null:
		_subscribe()


func _subscribe() -> void:
	var owner: ForgeEntity = _context.Owner
	_subscriptions = [
		owner.SubscribeAttribute(MANA, _on_mana_changed),
		owner.SubscribeEvent("event.damage.taken", _on_damage_taken),
	]


func _unsubscribe() -> void:
	for subscription in _subscriptions:
		subscription.Cancel()
	_subscriptions = []


func _on_mana_changed(value: int, _change: int) -> void:
	if value < 10:
		_context.End()


# Hits are the server's, so only the server's run hears them; the mana they cost reaches the client as the player's
# state.
func _on_damage_taken(_source: ForgeEntity, _target: ForgeEntity, _magnitude: float, _payload: Variant) -> void:
	_context.Owner.ExecuteCue("cue.sfx.absorb")
	_context.CommitCost()
